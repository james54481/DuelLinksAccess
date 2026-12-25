using System;
using System.Text;
using System.Globalization;

namespace DuelLinksAccess
{
    internal static class TextEditorWindowScript
    {
        private static string Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text ?? ""));
        internal static string Build(string title, string field, string initial, string apply, string cancel,
            string limits, int minimum, int maximum, long owner)
        {
            var result = new StringBuilder();
            result.AppendLine("$ErrorActionPreference = 'Stop'");
            result.AppendLine("function Decode([string]$v) { [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($v)) }");
            result.AppendLine("$title = Decode '" + Encode(title) + "'");
            result.AppendLine("$field = Decode '" + Encode(field) + "'");
            result.AppendLine("$initial = Decode '" + Encode(initial) + "'");
            result.AppendLine("$apply = Decode '" + Encode(apply) + "'");
            result.AppendLine("$cancel = Decode '" + Encode(cancel) + "'");
            result.AppendLine("$limits = Decode '" + Encode(limits) + "'");
            result.AppendLine("$minimum = " + minimum.ToString(CultureInfo.InvariantCulture));
            result.AppendLine("$maximum = " + maximum.ToString(CultureInfo.InvariantCulture));
            result.AppendLine("$ownerHandle = [IntPtr]::new(" + owner.ToString(CultureInfo.InvariantCulture) + ")");
            result.Append(@"
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
public sealed class DLAEditorOwner : IWin32Window {
 private IntPtr handle; public DLAEditorOwner(IntPtr value) { handle=value; }
 public IntPtr Handle { get { return handle; } }
}
public static class DLAEditorFocus {
 [DllImport(""user32.dll"")] public static extern IntPtr GetForegroundWindow();
 [DllImport(""user32.dll"")] public static extern bool SetForegroundWindow(IntPtr handle);
}
'@ -ReferencedAssemblies System.Windows.Forms
[Windows.Forms.Application]::EnableVisualStyles()
$form = New-Object Windows.Forms.Form
$form.Text = $title
$form.Width = 420
$form.Height = 150
$form.ShowInTaskbar = $ownerHandle -eq [IntPtr]::Zero
$form.StartPosition = if ($ownerHandle -eq [IntPtr]::Zero) { 'CenterScreen' } else { 'CenterParent' }
$box = New-Object Windows.Forms.TextBox
$box.AccessibleName = $field
$box.AccessibleDescription = $limits
$box.MaxLength = $maximum
$box.SetBounds(12,12,375,24)
$box.Text = $initial
$ok = New-Object Windows.Forms.Button
$ok.Text = $apply
$ok.DialogResult = 'OK'
$ok.SetBounds(190,48,95,26)
$cancelButton = New-Object Windows.Forms.Button
$cancelButton.Text = $cancel
$cancelButton.DialogResult = 'Cancel'
$cancelButton.SetBounds(292,48,95,26)
$form.Controls.AddRange(@($box,$ok,$cancelButton))
$form.AcceptButton = $ok
$form.CancelButton = $cancelButton
$ok.Enabled = $box.Text.Trim().Length -ge $minimum
$box.Add_TextChanged({ $ok.Enabled = $box.Text.Trim().Length -ge $minimum })
$form.ActiveControl = $box
$script:attempts = 0
$script:focusReported = $false
$timer = New-Object Windows.Forms.Timer
$timer.Interval = 200
$timer.Add_Tick({
    $script:attempts++
    $foreground = [DLAEditorFocus]::GetForegroundWindow()
    # Never reclaim focus after the user switches to an unrelated application.
    if ($foreground -eq $ownerHandle -or $foreground -eq $form.Handle -or $foreground -eq [IntPtr]::Zero) {
        $form.Activate()
        [DLAEditorFocus]::SetForegroundWindow($form.Handle) | Out-Null
        $box.Focus() | Out-Null
    }
    if ($box.Focused -and [DLAEditorFocus]::GetForegroundWindow() -eq $form.Handle) {
        if (!$script:focusReported) { [Console]::WriteLine('STATE:FOCUSED'); $script:focusReported = $true }
        $timer.Stop()
    } elseif ($script:attempts -ge 4) {
        [Console]::WriteLine('STATE:NOTFOCUSED')
        $timer.Stop()
    }
})
$form.Add_Shown({
    [Console]::WriteLine('STATE:SHOWN')
    $box.SelectAll()
    $timer.Start()
})
$form.Add_Activated({ $box.Focus() | Out-Null })
try {
    $dialogResult = if ($ownerHandle -eq [IntPtr]::Zero) { $form.ShowDialog() } else {
        $form.ShowDialog([DLAEditorOwner]::new($ownerHandle))
    }
    if ($dialogResult -eq 'OK') {
        [Console]::WriteLine('OK:' + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($box.Text)))
    } else { [Console]::WriteLine('STATE:CANCELLED') }
} finally { $timer.Stop(); $timer.Dispose(); $form.Dispose() }
");
            return result.ToString();
        }
    }
}
