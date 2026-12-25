using System;
using UnityEngine;
namespace DuelLinksAccess
{
    public partial class TicketExchangeHandler
    {
        private bool _ticketOperationsOpen;
        private int _ticketOperationIndex;
        private float _ticketOperationRefreshAt;
        private float _ticketListPollAt;
        private string _ticketDisplayedSignature;
        private bool SupportsCardListOperations()
        {
            string mode = GetModeName();
            return TicketBrowseSourcePolicy.SupportsCardListOperations(mode,
                mode != "RespectOrb" || _vc?.isCardTab == true);
        }

        private bool IsCurrencyCardExchange() => TicketBrowseSourcePolicy.IsCurrencyCardExchange(GetModeName());

        private static bool IsVisible(Behaviour control)
            => control != null && control.isActiveAndEnabled;
        private string TicketDisplayedSignature()
        {
            if (_vc == null || !SupportsCardListOperations() || _vc.mainChoiceData == null) return null;
            var data = _vc.mainChoiceData;
            var signature = new System.Text.StringBuilder();
            int count = data.GetListNum();
            signature.Append(_vc.GetInstanceID()).Append(':').Append(count);
            // BOX catalogues contain thousands of entries. Sample for routine
            // detection; explicit operations also schedule a full list refresh.
            int samples = IsCurrencyCardExchange() ? Math.Min(count, 21) : count;
            for (int n = 0; n < samples; n++) {
                int index = samples == count || samples < 2 ? n : (int)((long)n * (count - 1) / (samples - 1));
                var card = data.GetListItem(index);
                signature.Append('|').Append(card.Mrk).Append(':').Append(card.Kirarity);
            }
            return signature.ToString();
        }
        private static readonly string[] TicketOperations = {
            "deck_operations_search", "deck_operations_sort", "deck_operations_filter",
            "ticket_filter_clear", "ticket_sort_reverse"
        };
        private bool ProcessTicketOperations()
        {
            if (!SupportsCardListOperations()) { _ticketOperationsOpen = false; return false; }
            if (!_ticketOperationsOpen) {
                if (!InputManager.TryConsumeKeyDown(KeyCode.M)) return false;
                if (IsCurrencyCardExchange())
                {
                    var controls = _vc?.filterAndSort;
                    if (!IsVisible(controls))
                    {
                        ScreenReader.Say(Loc.Get("deck_operations_unavailable"));
                        return true;
                    }
                    // The game starts with its native tools folded away. Mirror
                    // opening only the small triangle, never a reward control.
                    if (IsVisible(controls.menuButton) && controls.menuButton.IsInteractable()
                        && !IsVisible(controls.searchButton))
                        controls.menuButton.isOn = !controls.menuButton.isOn;
                }
                _ticketOperationsOpen = true; _ticketOperationIndex = 0;
                ScreenReader.Say(Loc.Get("ticket_operations_help"));
                ScreenReader.SayQueued(Loc.Get(TicketOperations[0]));
                return true;
            }
            if (InputManager.TryConsumeKeyDown(KeyCode.Escape) || InputManager.TryConsumeKeyDown(KeyCode.Backspace)
                || InputManager.TryConsumeKeyDown(KeyCode.M)) {
                _ticketOperationsOpen = false; AnnounceCurrentCard(); return true;
            }
            if (InputManager.TryConsumeListBoundary(TicketOperations.Length, out int boundaryIndex))
            {
                _ticketOperationIndex = boundaryIndex;
                ScreenReader.Say(Loc.Get(TicketOperations[_ticketOperationIndex]));
                return true;
            }

            if (InputManager.TryConsumeKeyDown(KeyCode.UpArrow)) {
                _ticketOperationIndex = (_ticketOperationIndex + TicketOperations.Length - 1) % TicketOperations.Length;
                ScreenReader.Say(Loc.Get(TicketOperations[_ticketOperationIndex]));
            } else if (InputManager.TryConsumeKeyDown(KeyCode.DownArrow)) {
                _ticketOperationIndex = (_ticketOperationIndex + 1) % TicketOperations.Length;
                ScreenReader.Say(Loc.Get(TicketOperations[_ticketOperationIndex]));
            } else if (InputManager.TryConsumeKeyDown(KeyCode.Tab)) ScreenReader.Say(Loc.Get(TicketOperations[_ticketOperationIndex]));
            else if (InputManager.TryConsumeKeyDown(KeyCode.Return) || InputManager.TryConsumeKeyDown(KeyCode.KeypadEnter)) {
                _ticketOperationsOpen = false;
                OpenTicketOperation(_ticketOperationIndex);
            }
            // Never pass keys through to select a card or confirm an exchange.
            return true;
        }
        private void OpenTicketOperation(int index)
        {
            try {
                var current = TryGetCardGetterVC();
                if (current == null || _vc == null || current.Pointer != _vc.Pointer)
                    throw new InvalidOperationException("Card list changed");
                var controls = current.filterAndSort;
                if (controls == null || !controls.gameObject.activeInHierarchy)
                    throw new InvalidOperationException("Filter controls unavailable");
                switch (index) {
                    case 0:
                        if (!IsVisible(controls.searchButton) || !controls.searchButton.IsInteractable()) throw new InvalidOperationException("Search disabled");
                        controls.SearchSettingClicked(true); break;
                    case 1:
                        if (IsCurrencyCardExchange() && !IsVisible(controls.sortButtonLabel))
                            throw new InvalidOperationException("Sort disabled");
                        controls.SortClicked(); break;
                    case 2:
                        if (!IsVisible(controls.filterButton) || !controls.filterButton.IsInteractable()) throw new InvalidOperationException("Filter disabled");
                        controls.FilterSettingClicked(true); break;
                    case 3:
                        if (!IsVisible(controls.clearButton) || !controls.clearButton.IsInteractable()) throw new InvalidOperationException("No filters to clear");
                        controls.clearButton.onClick.Invoke(); break;
                    case 4:
                        if (!IsVisible(controls.orderButton) || !controls.orderButton.IsInteractable()) throw new InvalidOperationException("Order disabled");
                        controls.orderButton.isOn = !controls.orderButton.isOn; break;
                    default: throw new InvalidOperationException("Unknown operation");
                }
                _ticketOperationRefreshAt = Time.unscaledTime + 0.5f;
                DebugLogger.Log(LogCategory.Handler, "TicketOperations", $"Opened native operation {index}");
            } catch (Exception ex) {
                DebugLogger.Log(LogCategory.Handler, "TicketOperations", ex.Message);
                ScreenReader.Say(Loc.Get("deck_operations_unavailable"));
            }
        }
        private void RefreshTicketAfterOperation()
        {
            if (!SupportsCardListOperations())
            {
                if (IsCurrencyCardExchange()) { _ticketDisplayedSignature = null; _ticketOperationRefreshAt = 0f; }
                return;
            }
            // Observe the actual native result, including zero matches and sort
            // changes. This also catches delayed native callbacks after closing.
            if (Time.unscaledTime >= _ticketListPollAt) {
                _ticketListPollAt = Time.unscaledTime + 0.3f;
                string signature = TicketDisplayedSignature();
                if (signature != _ticketDisplayedSignature
                    && (_ticketDisplayedSignature != null || GetModeName() == "CardTrader" || IsCurrencyCardExchange()))
                    _ticketOperationRefreshAt = Time.unscaledTime;
                _ticketDisplayedSignature = signature;
            }
            if (_ticketOperationRefreshAt <= 0f || Time.unscaledTime < _ticketOperationRefreshAt) return;
            _ticketOperationRefreshAt = 0f;
            int mrk = _focusIndex >= 0 && _focusIndex < _cardIds.Count ? _cardIds[_focusIndex] : 0;
            long rarity = _focusIndex >= 0 && _focusIndex < _cardKirarities.Count ? _cardKirarities[_focusIndex] : -1;
            if (IsCurrencyCardExchange() && _vc?.mainChoiceData == null)
            {
                _ticketOperationRefreshAt = Time.unscaledTime + 0.25f;
                return;
            }
            RefreshCardList();
            _focusIndex = 0;
            for (int n = 0; n < _cardIds.Count; n++)
                if (_cardIds[n] == mrk && _cardKirarities[n] == rarity) { _focusIndex = n; break; }
            _confirmFocused = false; _ticketSelectedFocused = false;
            ScreenReader.Say(Loc.Get("ticket_filter_result", _cardIds.Count));
            if (_cardIds.Count > 0) {
                ScreenReader.SayQueued(CardFormatter.FormatCompact(_cardIds[_focusIndex]));
            }
        }
    }
}