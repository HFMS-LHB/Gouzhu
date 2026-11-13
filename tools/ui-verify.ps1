# 开发期 UI 验证脚本（Windows）：通过 UI Automation 操作运行中的 HealthTracker 桌面窗口并截图。
# 用法示例：
#   pwsh -File tools/ui-verify.ps1 -Steps "tab 指标; shot metrics.png"
#   pwsh -File tools/ui-verify.ps1 -Steps "click 血压; wait 1; shot detail.png"
# 步骤：
#   tab <名称>        选中 Shell 标签页（健康 / 指标 / 设置）
#   click <文本>      点击 UI 自动化树中名称匹配的控件
#   itemclick <文本>  点击包含指定文本的列表项（点击其左上区域，避开内部按钮）
#   shot <文件名>     截取应用窗口并保存到工作区根目录
#   wait <秒>         等待
param([string]$Steps = "")

Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public struct RECT { public int Left, Top, Right, Bottom; }
public class Win32Ui {
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, IntPtr dwExtraInfo);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
  public static void ScrollAt(int x, int y, int delta) {
    SetCursorPos(x, y);
    mouse_event(0x0800, 0, 0, unchecked((uint)delta), IntPtr.Zero);
  }
}
public struct POINT { public int X, Y; }
'@

$script:TopMost = [IntPtr](-1)
$script:NoTopMost = [IntPtr](-2)

$script:proc = Get-Process HealthTracker -ErrorAction Stop | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
$script:handle = $script:proc.MainWindowHandle
$script:rect = New-Object RECT
[Win32Ui]::GetWindowRect($script:handle, [ref]$script:rect) | Out-Null
[Win32Ui]::SetForegroundWindow($script:handle) | Out-Null

function Get-Root {
    [System.Windows.Automation.AutomationElement]::FromHandle($script:handle)
}

function Find-Element([string]$text) {
    for ($attempt = 0; $attempt -lt 6; $attempt++) {
        $root = Get-Root
        $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
        $found = $all | Where-Object { $_.Current.Name -eq $text } | Select-Object -First 1
        if ($found) { return $found }
        Start-Sleep -Milliseconds 400
    }
    return $null
}

function Find-ItemContaining([string]$text) {
    $root = Get-Root
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $items = $all | Where-Object { $_.Current.ControlType.ProgrammaticName -eq 'ControlType.ListItem' }
    foreach ($item in $items) {
        $children = $item.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
        if ($children | Where-Object { $_.Current.Name -eq $text }) { return $item }
    }
    return $null
}

function Invoke-Focus {
    [Win32Ui]::ShowWindow($script:handle, 9) | Out-Null
    [Win32Ui]::SetWindowPos($script:handle, $script:TopMost, 0, 0, 0, 0, 0x0001 -bor 0x0002) | Out-Null
    [Win32Ui]::BringWindowToTop($script:handle) | Out-Null
    [Win32Ui]::SetForegroundWindow($script:handle) | Out-Null
    Start-Sleep -Milliseconds 350
}

function Invoke-Unfocus {
    [Win32Ui]::SetWindowPos($script:handle, $script:NoTopMost, 0, 0, 0, 0, 0x0001 -bor 0x0002) | Out-Null
}

function Invoke-Click([double]$x, [double]$y) {
    Invoke-Focus
    [Win32Ui]::SetCursorPos([int]$x, [int]$y) | Out-Null
    Start-Sleep -Milliseconds 250
    [Win32Ui]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [Win32Ui]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)
}

function Invoke-Scroll([int]$delta) {
    Invoke-Focus
    [Win32Ui]::GetWindowRect($script:handle, [ref]$script:rect) | Out-Null
    [Win32Ui]::ScrollAt([int]($script:rect.Left + 400), [int]($script:rect.Top + 620), $delta)
    Start-Sleep -Milliseconds 400
}

function Save-WindowShot([string]$fileName) {
    Invoke-Focus
    Start-Sleep -Milliseconds 500

    [Win32Ui]::GetWindowRect($script:handle, [ref]$script:rect) | Out-Null
    $w = [Math]::Max(1, $script:rect.Right - $script:rect.Left)
    $h = [Math]::Max(1, $script:rect.Bottom - $script:rect.Top)

    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($script:rect.Left, $script:rect.Top, 0, 0, $bmp.Size)

    $path = Join-Path (Get-Location) $fileName
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    "shot -> $path ($w x $h)"
}

foreach ($rawStep in $Steps.Split(';')) {
    $step = $rawStep.Trim()
    if (-not $step) { continue }
    $parts = $step.Split(' ', 2)
    $verb = $parts[0]
    $arg = if ($parts.Count -gt 1) { $parts[1] } else { '' }

    switch ($verb) {
        'drag' {
            # 窗口内坐标拖动：drag x1,y1,x2,y2
            $coords = $arg.Split(',')
            $x1 = [int]($script:rect.Left + [double]$coords[0])
            $y1 = [int]($script:rect.Top + [double]$coords[1])
            $x2 = [int]($script:rect.Left + [double]$coords[2])
            $y2 = [int]($script:rect.Top + [double]$coords[3])
            Invoke-Focus
            [Win32Ui]::SetCursorPos($x1, $y1) | Out-Null
            Start-Sleep -Milliseconds 300
            [Win32Ui]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)
            Start-Sleep -Milliseconds 850
            for ($i = 1; $i -le 14; $i++) {
                $nx = [int]($x1 + ($x2 - $x1) * $i / 14)
                $ny = [int]($y1 + ($y2 - $y1) * $i / 14)
                [Win32Ui]::SetCursorPos($nx, $ny) | Out-Null
                Start-Sleep -Milliseconds 50
            }
            Start-Sleep -Milliseconds 500
            [Win32Ui]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)
            Start-Sleep -Milliseconds 1200
            "drag -> $arg"
        }
        'swipe' {
            # 窗口内快速横向滑动：swipe x1,y1,x2,y2
            $coords = $arg.Split(',')
            $x1 = [int]($script:rect.Left + [double]$coords[0])
            $y1 = [int]($script:rect.Top + [double]$coords[1])
            $x2 = [int]($script:rect.Left + [double]$coords[2])
            $y2 = [int]($script:rect.Top + [double]$coords[3])
            Invoke-Focus
            [Win32Ui]::SetCursorPos($x1, $y1) | Out-Null
            Start-Sleep -Milliseconds 150
            [Win32Ui]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)
            for ($i = 1; $i -le 10; $i++) {
                $nx = [int]($x1 + ($x2 - $x1) * $i / 10)
                $ny = [int]($y1 + ($y2 - $y1) * $i / 10)
                [Win32Ui]::SetCursorPos($nx, $ny) | Out-Null
                Start-Sleep -Milliseconds 15
            }
            [Win32Ui]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)
            Start-Sleep -Milliseconds 1200
            "swipe -> $arg"
        }
        'clickat' {
            $coords = $arg.Split(',')
            Invoke-Click ($script:rect.Left + [double]$coords[0]) ($script:rect.Top + [double]$coords[1])
            Start-Sleep -Milliseconds 900
            "clickat -> $arg"
        }
        'type' {
            [System.Windows.Forms.SendKeys]::SendWait($arg)
            Start-Sleep -Milliseconds 400
            "type -> $arg"
        }
        'move' {
            $coords = $arg.Split(',')
            [Win32Ui]::SetCursorPos([int]($script:rect.Left + [double]$coords[0]), [int]($script:rect.Top + [double]$coords[1])) | Out-Null
            Start-Sleep -Milliseconds 900
            "move -> $arg"
        }
        'wait' { Start-Sleep -Seconds ([double]$arg) }
        'scroll' { Invoke-Scroll ([int]$arg) }
        'tab' {
            $element = Find-Element $arg
            if (-not $element) { throw "未找到标签页: $arg" }
            $pattern = $element.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
            $pattern.Select()
            Start-Sleep -Milliseconds 1200
            "tab -> $arg"
        }
        'click' {
            $element = Find-Element $arg
            if (-not $element) { throw "未找到控件: $arg" }
            $b = $element.Current.BoundingRectangle
            Invoke-Click ($b.X + $b.Width / 2) ($b.Y + $b.Height / 2)
            Start-Sleep -Milliseconds 1200
            "click -> $arg"
        }
        'setedit' {
            # 设置第 N 个输入框（0 开始）的值，可包含任意字符：setedit 0 测试指标
            $parts2 = $arg.Split(' ', 2)
            $index = [int]$parts2[0]
            $value = if ($parts2.Count -gt 1) { $parts2[1] } else { '' }
            $root = Get-Root
            $edits = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
                (New-Object System.Windows.Automation.PropertyCondition(
                    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                    [System.Windows.Automation.ControlType]::Edit)))
            if ($index -ge $edits.Count) { throw "输入框不足: 需要索引 $index，实际 $($edits.Count) 个" }
            $edits[$index].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($value)
            Start-Sleep -Milliseconds 400
            "setedit -> [$index] $value"
        }
        'edits' {
            # 依次设置页面中前 N 个输入框的值，例如 "edits 118,76"
            $values = $arg.Split(',')
            $root = Get-Root
            $edits = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
                (New-Object System.Windows.Automation.PropertyCondition(
                    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                    [System.Windows.Automation.ControlType]::Edit)))
            for ($i = 0; $i -lt $values.Count -and $i -lt $edits.Count; $i++) {
                $edits[$i].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($values[$i])
                Start-Sleep -Milliseconds 200
            }
            "edits -> $arg"
        }
        'into' {
            $element = $null
            for ($attempt = 0; $attempt -lt 10; $attempt++) {
                $element = Find-ItemContaining $arg
                if ($element) {
                    $b = $element.Current.BoundingRectangle
                    if (-not ([double]::IsInfinity($b.X) -or [double]::IsInfinity($b.Y))) { break }
                    try {
                        $element.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern).ScrollIntoView()
                    } catch { }
                    Start-Sleep -Milliseconds 500
                    continue
                }

                # 目标项尚未实例化：滚动列表继续找
                $root = Get-Root
                $list = $root.FindFirst(
                    [System.Windows.Automation.TreeScope]::Descendants,
                    (New-Object System.Windows.Automation.PropertyCondition(
                        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                        [System.Windows.Automation.ControlType]::List)))
                if ($list) {
                    try {
                        $scroll = $list.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
                        $scroll.Scroll([System.Windows.Automation.ScrollAmount]::NoAmount,
                                       [System.Windows.Automation.ScrollAmount]::LargeIncrement)
                    } catch { }
                }
                Start-Sleep -Milliseconds 500
            }

            if (-not $element) { throw "未找到列表项: $arg" }
            "into -> $arg"
        }
        'itemclick' {
            $element = Find-ItemContaining $arg
            if (-not $element) { throw "未找到列表项: $arg" }
            $b = $element.Current.BoundingRectangle
            if ([double]::IsInfinity($b.X) -or [double]::IsInfinity($b.Y)) {
                throw "列表项不在可视区域: $arg（请先 scroll 滚动到该位置）"
            }
            Invoke-Click ($b.X + 60) ($b.Y + 30)
            Start-Sleep -Milliseconds 1500
            "itemclick -> $arg"
        }
        'shot' {
            Save-WindowShot $arg
        }
        default { throw "未知步骤: $step" }
    }
}
