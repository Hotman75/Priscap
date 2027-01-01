# Moves the real mouse to a button of the window and clicks, as a person would: messages sent to the window would prove
# nothing about what is really under the pointer. Prints the state of the window afterwards, or the names of its buttons,
# or what can be seen of them: the color around the sign, and whether there is a sign; or, with the mouse on the last one,
# its color from the very top of the window to the end of the bar, and what Windows would do from its top and its middle.
# 'slip' presses the last one, then lets go on the edge above it.
param([Parameter(Mandatory)][int]$ProcessId, [ValidateSet('minimize', 'maximize', 'close', 'restore', 'names', 'picture', 'lit', 'slip')][string]$Action)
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
[DllImport("user32.dll")] public static extern bool PrintWindow(nint window, nint graphics, uint flags);
[DllImport("user32.dll")] public static extern bool ClientToScreen(nint window, ref System.Drawing.Point point);
[DllImport("user32.dll")] public static extern nint WindowFromPoint(System.Drawing.Point point);
[DllImport("user32.dll")] public static extern nint SendMessage(nint window, int message, nint first, nint second);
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

if ($Action -eq 'picture') {
    $rect = [Test.Native+Rect]::new()
    [void][Test.Native]::GetClientRect($window, [ref]$rect)
    # The mouse may still be where the last click closed a window, and light a button of this one.
    $away = [System.Drawing.Point]::new($rect.Right / 2, $rect.Bottom / 2)
    [void][Test.Native]::ClientToScreen($window, [ref]$away)
    [void][Test.Native]::SetCursorPos($away.X, $away.Y)
    Start-Sleep -Milliseconds 500
    $scale = [Test.Native]::GetDpiForWindow($window) / 96
    $picture = [System.Drawing.Bitmap]::new($rect.Right, $rect.Bottom)
    $graphics = [System.Drawing.Graphics]::FromImage($picture)
    $target = $graphics.GetHdc()
    # The content of the window alone (1), as the screen shows it (2), even behind another window.
    $isDone = [Test.Native]::PrintWindow($window, $target, 3)
    $graphics.ReleaseHdc($target)
    if (-not $isDone) { throw 'The window gave no picture.' }
    foreach ($fromRight in 115, 69, 23) {
        $x = [int]($rect.Right - $fromRight * $scale)
        $y = [int](31 * $scale)
        $around = foreach ($side in -20, 20) { foreach ($height in -24, 24) { $picture.GetPixel($x + $side * $scale, $y + $height * $scale).Name.Substring(2) } }
        $half = [int](7 * $scale)
        $light = 0
        foreach ($i in -$half..$half) { foreach ($j in -$half..$half) { if ($picture.GetPixel($x + $i, $y + $j).GetBrightness() -gt 0.3) { $light++ } } }
        '{0} {1}' -f (($around | Select-Object -Unique) -join ','), ($light -ge 8 ? 'sign' : 'nothing')
    }
    $picture.Dispose()
    return
}

if ($Action -eq 'lit') {
    $rect = [Test.Native+Rect]::new()
    [void][Test.Native]::GetClientRect($window, [ref]$rect)
    $scale = [Test.Native]::GetDpiForWindow($window) / 96
    $x = [int]($rect.Right - 23 * $scale)
    $corner = [System.Drawing.Point]::new(0, 0)
    [void][Test.Native]::ClientToScreen($window, [ref]$corner)
    [void][Test.Native]::SetWindowPos($window, -1, 0, 0, 0, 0, 0x13)
    try {
        foreach ($height in 1, 31) {
            $place = [System.Drawing.Point]::new($corner.X + $x, $corner.Y + $height * $scale)
            $under = [Test.Native]::WindowFromPoint($place)
            [Test.Native]::SendMessage($under, 0x84, 0, ($place.Y -shl 16) -bor ($place.X -band 0xFFFF)).ToString()
        }
        [void][Test.Native]::SetCursorPos($corner.X + $x, $corner.Y + 45 * $scale)
        Start-Sleep -Milliseconds 400
        $picture = [System.Drawing.Bitmap]::new($rect.Right, $rect.Bottom)
        $graphics = [System.Drawing.Graphics]::FromImage($picture)
        $target = $graphics.GetHdc()
        $isDone = [Test.Native]::PrintWindow($window, $target, 3)
        $graphics.ReleaseHdc($target)
        if (-not $isDone) { throw 'The window gave no picture.' }
        $colors = foreach ($y in 0..([int](57 * $scale))) { $picture.GetPixel($x - 15 * $scale, $y).Name.Substring(2) }
        ($colors | Select-Object -Unique) -join ','
        $picture.Dispose()
    } finally { [void][Test.Native]::SetWindowPos($window, -2, 0, 0, 0, 0, 0x13) }
    return
}

if ($Action -eq 'restore') { [void][Test.Native]::ShowWindow($window, 9) }
else {
    # Above the other windows for the time of the click, never for good.
    [void][Test.Native]::SetWindowPos($window, -1, 0, 0, 0, 0, 0x13)
    $rect = [Test.Native+Rect]::new()
    [void][Test.Native]::GetClientRect($window, [ref]$rect)
    $scale = [Test.Native]::GetDpiForWindow($window) / 96
    $fromRight = @{ minimize = 115; maximize = 69; close = 23; slip = 23 }[$Action]
    $point = [System.Drawing.Point]::new($rect.Right - $fromRight * $scale, 24 * $scale)
    [void][Test.Native]::ClientToScreen($window, [ref]$point)
    [void][Test.Native]::SetCursorPos($point.X, $point.Y)
    Start-Sleep -Milliseconds 150
    [Test.Native]::mouse_event(2, 0, 0, 0, 0)
    Start-Sleep -Milliseconds 60
    if ($Action -eq 'slip') {
        [void][Test.Native]::SetCursorPos($point.X, $point.Y - 23 * $scale)
        Start-Sleep -Milliseconds 150
    }
    [Test.Native]::mouse_event(4, 0, 0, 0, 0)
    Start-Sleep -Milliseconds 100
    [void][Test.Native]::SetWindowPos($window, -2, 0, 0, 0, 0, 0x13)
}
Start-Sleep -Milliseconds 500
if (-not (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue)) { 'closed' }
elseif ([Test.Native]::IsIconic($window)) { 'minimized' }
elseif ([Test.Native]::IsZoomed($window)) { 'maximized' }
else { 'normal' }
