using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MemoryManager.Helpers
{
    /// <summary>
    /// 解决内层 ScrollViewer（如 DataGrid 自带的）吞掉滚轮事件导致外层滚不动的经典问题。
    /// 用法：挂在外层 ScrollViewer 上： helpers:ScrollViewerHelper.WheelForwarding="True"
    /// 原理：外层在 PreviewMouseWheel（隧道，先于内层冒泡）里统一接管，
    ///       如果有可滚的内嵌 ScrollViewer 就让它滚；否则外层自己滚。
    ///       这样无论焦点在 DataGrid 上还是卡片上，滚轮都能正确路由。
    /// </summary>
    public static class ScrollViewerHelper
    {
        public static readonly DependencyProperty WheelForwardingProperty =
            DependencyProperty.RegisterAttached(
                "WheelForwarding",
                typeof(bool),
                typeof(ScrollViewerHelper),
                new UIPropertyMetadata(false, OnWheelForwardingChanged));

        public static bool GetWheelForwarding(DependencyObject d) => (bool)d.GetValue(WheelForwardingProperty);
        public static void SetWheelForwarding(DependencyObject d, bool value) => d.SetValue(WheelForwardingProperty, value);

        private static void OnWheelForwardingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not ScrollViewer sv) return;
            if ((bool)e.NewValue)
                sv.PreviewMouseWheel += OnPreviewMouseWheel;
            else
                sv.PreviewMouseWheel -= OnPreviewMouseWheel;
        }

        private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var outer = (ScrollViewer)sender;

            // 1. 先找到鼠标位置下最内层的 ScrollViewer（如果有）
            var inner = FindInnermostScrollViewerAt((FrameworkElement)outer, e.GetPosition(outer));

            // 2. 如果内层不是外层自己，且内层能滚，就让内层处理
            if (inner != null && !ReferenceEquals(inner, outer) && CanScrollVertically(inner, e.Delta))
            {
                // 让内层按 WPF 默认方式滚（就是把滚轮事件转成 ChangeView）
                inner.ScrollToVerticalOffset(inner.VerticalOffset - e.Delta * 3);
                e.Handled = true;
                return;
            }

            // 3. 否则外层自己滚
            if (CanScrollVertically(outer, e.Delta))
            {
                outer.ScrollToVerticalOffset(outer.VerticalOffset - e.Delta * 3);
                e.Handled = true;
                return;
            }

            // 4. 都滚不动，别 Handled，让事件继续往上冒泡
        }

        private static ScrollViewer FindInnermostScrollViewerAt(FrameworkElement root, Point p)
        {
            ScrollViewer result = null;
            HitTestResult hit = VisualTreeHelper.HitTest(root, p);
            if (hit?.VisualHit == null) return null;

            // 从命中元素往上找最近的 ScrollViewer
            var el = hit.VisualHit as DependencyObject;
            while (el != null)
            {
                if (el is ScrollViewer sv) { result = sv; break; }
                el = VisualTreeHelper.GetParent(el);
            }
            return result;
        }

        private static bool CanScrollVertically(ScrollViewer sv, int delta)
        {
            if (sv == null) return false;
            if (sv.ScrollableHeight <= 1) return false;

            if (delta > 0) return sv.VerticalOffset > 0;
            if (delta < 0) return sv.VerticalOffset < sv.ScrollableHeight - 1;
            return false;
        }
    }
}
