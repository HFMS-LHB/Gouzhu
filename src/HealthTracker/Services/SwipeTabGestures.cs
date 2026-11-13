using System.Windows.Input;

namespace HealthTracker.Services;

/// <summary>
/// 给指定区域挂上"左右滑动切换标签页"手势。
/// 只挂在非滚动、非拖拽区域（概览卡、标题行等），避免和滚动/拖拽冲突。
/// 触摸用 <see cref="SwipeGestureRecognizer"/>；Windows 鼠标拖动用 <see cref="PointerGestureRecognizer"/> 兜底。
/// </summary>
public static class SwipeTabGestures
{
    private const double MouseSwipeThreshold = 80;

    public static void Attach(View view, ICommand? swipeLeft, ICommand? swipeRight)
    {
        if (swipeLeft is not null)
        {
            var left = new SwipeGestureRecognizer { Direction = SwipeDirection.Left, Threshold = 60 };
            left.Swiped += (_, _) => Execute(swipeLeft);
            view.GestureRecognizers.Add(left);
        }

        if (swipeRight is not null)
        {
            var right = new SwipeGestureRecognizer { Direction = SwipeDirection.Right, Threshold = 60 };
            right.Swiped += (_, _) => Execute(swipeRight);
            view.GestureRecognizers.Add(right);
        }

        if (DeviceInfo.Platform == DevicePlatform.WinUI)
        {
            Point? pressed = null;
            var pointer = new PointerGestureRecognizer();

            pointer.PointerPressed += (_, e) => pressed = e.GetPosition(view);

            pointer.PointerReleased += (_, e) =>
            {
                if (pressed is not { } start || e.GetPosition(view) is not { } end)
                {
                    return;
                }

                pressed = null;

                var dx = end.X - start.X;
                var dy = end.Y - start.Y;

                if (Math.Abs(dx) < MouseSwipeThreshold || Math.Abs(dx) < Math.Abs(dy) * 1.5)
                {
                    return;
                }

                Execute(dx < 0 ? swipeLeft : swipeRight);
            };

            view.GestureRecognizers.Add(pointer);
        }
    }

    private static void Execute(ICommand? command)
    {
        if (command is not null && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }
}
