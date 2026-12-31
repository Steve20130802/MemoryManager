using System;
using System.Windows;

namespace MemoryManager.ViewModels
{
    /// <summary>
    /// 主窗口导航项。支持惰性页面：传入工厂时，只有该 Tab 首次被选中（WPF 才会读取 View）才构造页面，
    /// 避免启动时把所有插件页一次性建出来占内存。
    /// </summary>
    public sealed class PageDescriptor
    {
        private readonly Func<FrameworkElement> _factory;
        private FrameworkElement _view;

        public string Title { get; }

        /// <summary>页面实例；惰性页面在首次读取时构造（WPF 绑定只在对应 Tab 被选中时读取）</summary>
        public FrameworkElement View => _view ??= _factory?.Invoke();

        /// <summary>惰性页面：首次显示时才调用工厂</summary>
        public PageDescriptor(string title, Func<FrameworkElement> factory)
        {
            Title = title;
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <summary>已构造好的页面（诊断页等启动时就要算好内容的场景）</summary>
        public PageDescriptor(string title, FrameworkElement view)
        {
            Title = title;
            _view = view ?? throw new ArgumentNullException(nameof(view));
        }
    }
}
