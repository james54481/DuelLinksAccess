using Il2CppYgomGame.SkillList;
using Il2CppYgomSystem.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DuelLinksAccess
{
    public partial class ScreenButtonHandler
    {
        private GameObject _skillExchangeFocusRoot;
        private string _skillExchangeFocusFilter;

        private static SkillTicketListViewController ReadSkillExchangeView(GameObject root)
        {
            var view = root.GetComponent<SkillTicketListViewController>();
            if (view != null) return view;
            var managers = ViewControllerManager.namedManager;
            if (managers != null && managers.TryGetValue("content", out var manager))
            {
                var top = manager?.GetStackTopViewController();
                if (top != null && top.gameObject == root)
                    return top.TryCast<SkillTicketListViewController>();
            }
            return null;
        }

        private static Toggle ReadSkillExchangeToggle(GameObject root, GameObject control)
        {
            if (!LabelExtractor.IsAlive(control) || !control.activeInHierarchy
                || !control.transform.IsChildOf(root.transform)) return null;
            var direct = control.GetComponent<Toggle>();
            if (direct != null) return direct;
            var filter = control.GetComponentInParent<SkillFilter>() ?? ReadSkillExchangeView(root)?.skillFilter;
            if (filter == null) return null;
            var nativeToggle = control.name switch
            {
                "Speed" => filter.speedOnly,
                "Rush" => filter.rushOnly,
                "Exchangeable" => filter.exchangeableButton,
                _ => null
            };
            return nativeToggle != null && nativeToggle.gameObject.activeInHierarchy
                && (nativeToggle.gameObject == control || nativeToggle.transform.IsChildOf(control.transform))
                ? nativeToggle : null;
        }

        private static string SkillExchangeFilterLabel(GameObject root, GameObject control, string name)
        {
            bool? selected = null;
            try
            {
                var toggle = ReadSkillExchangeToggle(root, control);
                if (toggle != null) selected = toggle.isOn;
            }
            catch (System.Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "SkillExchangeFilters", ex.Message);
            }
            var key = SkillExchangeFilterPolicy.SelectionKey(selected);
            return key == null ? name : Loc.Get(key, name);
        }

        private void ApplySkillExchangeFilters(GameObject root)
        {
            if (root == null || root.name != SkillExchangeFilterPolicy.Screen) return;
            // Exclude scroll chrome from keyboard navigation, not from the game's scrollbar.
            _items.RemoveAll(item => item.Go != null && SkillExchangeFilterPolicy.HideControl(
                root.name, item.Go.name, item.Go.GetComponentInParent<Scrollbar>() != null));
            foreach (var item in _items)
            {
                if (item.Go == null || !SkillExchangeFilterPolicy.IsFilter(root.name, item.Go.name)) continue;
                var control = item.Go;
                var name = item.Label;
                item.LiveLabel = () => SkillExchangeFilterLabel(root, control, name);
                item.Label = item.LiveLabel();
                DebugLogger.Log(LogCategory.Handler, "SkillExchangeFilters", $"{control.name}: {item.Label}");
            }
        }

        private bool ScheduleSkillExchangeFilterRefresh(GameObject go)
        {
            if (_screenRoot == null || go == null
                || !SkillExchangeFilterPolicy.IsFilter(_screenRoot.name, go.name)
                || !go.transform.IsChildOf(_screenRoot.transform)) return false;
            _skillExchangeFocusRoot = _screenRoot;
            _skillExchangeFocusFilter = go.name;
            _tabRescanDelay = 0.45f;
            return true;
        }

        private void ClearSkillExchangeFilterFocus()
        {
            _skillExchangeFocusRoot = null;
            _skillExchangeFocusFilter = null;
        }

        private bool RestoreSkillExchangeFilterFocus()
        {
            if (_skillExchangeFocusFilter == null) return false;
            var tab = _skillExchangeFocusFilter;
            var root = _skillExchangeFocusRoot;
            ClearSkillExchangeFilterFocus();
            if (root == null || root != _screenRoot) return false;
            int index = _items.FindIndex(item => item.Go != null && item.Go.name == tab
                && item.Go.transform.IsChildOf(root.transform));
            if (index < 0) return false;
            _focusIndex = index;
            AnnounceCurrentItem();
            return true;
        }
    }
}