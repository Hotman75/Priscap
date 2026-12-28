# Moves the real mouse to a button of the window and clicks, as a person would: messages sent to the window would prove
# nothing about what is really under the pointer. Prints the state of the window afterwards, or the names of its buttons.
param([Parameter(Mandatory)][int]$ProcessId, [ValidateSet('minimize', 'maximize', 'close', 'restore', 'names')][string]$Action)
$ErrorActionPreference = 'Stop'
Add-Type -Namespace Test -Name Native -MemberDefinition @'
public struct Rect { public int Left, Top, Right, Bottom; }
[DllImport("user32.dll")] public static extern nint SetThreadDpiAwarenessContext(nint context);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowEx(nint parent, nint after, string name, string title);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(nint window, System.Text.StringBuilder name, int length);
[DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out int process);
[DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
// A tooltip can pass for the main window of a program, so the class of the window decides.
public static nint WindowOf(int process)
{
    var name = new System.Text.StringBuilder(256);
    for (nint window = 0; (window = FindWindowEx(0, window, null, null)) != 0;)
    {
        GetWindowThreadProcessId(window, out var owner);
        if (owner != process || !IsWindowVisible(window)) continue;
        GetClassName(window, name, name.Capacity);
        if (name.ToString().StartsWith("WindowsForms10.Window")) return window;
    }
    return 0;
}
[DllImport("user32.dll")] public static extern bool GetClientRect(nint window, out Rect rect);
[DllImport("user32.dll")] public static extern bool ClientToScreen(nint window, ref System.Drawing.Point point);
[DllImport("user32.dll")] public static extern uint GetDpiForWindow(nint window);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, uint data, nint extra);
[DllImport("user32.dll")] public static extern bool IsIconic(nint window);
[DllImport("user32.dll")] public static extern bool IsZoomed(nint window);
[DllImport("user32.dll")] public static extern bool ShowWindow(nint window, int command);
[DllImport("user32.dll")] public static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
'@ -ReferencedAssemblies System.Drawing.Primitives
[void][Test.Native]::SetThreadDpiAwarenessContext(-4)
$window = [Test.Native]::WindowOf($ProcessId)
if ($window -eq 0) { throw 'The program has no window.' }

if ($Action -eq 'names') {
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $isButton = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Button)
    $children = [Windows.Automation.AutomationElement]::FromHandle($window).FindAll('Children', [Windows.Automation.Condition]::TrueCondition)
    foreach ($child in $children) {
        # The page has its own buttons, in its own tree.
        if ($child.Current.ClassName -match 'Chrome') { continue }
        foreach ($button in $child.FindAll('Children', $isButton)) { $button.Current.Name }
    }
    return
}

if ($Action -eq 'restore') { [void][Test.Native]::ShowWindow($window, 9) }
else {
    # Above the other windows for the time of the click, never for good.
    [void][Test.Native]::SetWindowPos($window, -1, 0, 0, 0, 0, 0x13)
    $rect = [Test.Native+Rect]::new()
    [void][Test.Native]::GetClientRect($window, [ref]$rect)
    $scale = [Test.Native]::GetDpiForWindow($window) / 96
    $fromRight = @{ minimize = 115; maximize = 69; close = 23 }[$Action]
    $point = [System.Drawing.Point]::new($rect.Right - $fromRight * $scale, 24 * $scale)
    [void][Test.Native]::ClientToScreen($window, [ref]$point)
    [void][Test.Native]::SetCursorPos($point.X, $point.Y)
    Start-Sleep -Milliseconds 150
    [Test.Native]::mouse_event(2, 0, 0, 0, 0)
    Start-Sleep -Milliseconds 60
    [Test.Native]::mouse_event(4, 0, 0, 0, 0)
    Start-Sleep -Milliseconds 100
    [void][Test.Native]::SetWindowPos($window, -2, 0, 0, 0, 0, 0x13)
}
Start-Sleep -Milliseconds 500
if (-not (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue)) { 'closed' }
elseif ([Test.Native]::IsIconic($window)) { 'minimized' }
elseif ([Test.Native]::IsZoomed($window)) { 'maximized' }
else { 'normal' }
