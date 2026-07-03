
using FileTray.Services;
using FileTray.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FileTray.Views;

public partial class MainWindow : Window
{
    private readonly WindowStateService _windowStateService;
    private readonly ITrayIconService _trayIconService;
    private readonly IIntakeService _intakeService;

    private bool _isDragPossible;
    private System.Windows.Point _dragStartPoint;
    private TrayItemViewModel? _dragStartItem;

    // 框选相关
    private bool _isSelecting;
    private System.Windows.Point _selectionStartPoint;
    private List<TrayItemViewModel> _preSelectedItems = new();

    public MainWindow(WindowStateService windowStateService, ITrayIconService trayIconService, IIntakeService intakeService, MainViewModel viewModel)
    {
        InitializeComponent();
        _windowStateService = windowStateService;
        _trayIconService = trayIconService;
        _intakeService = intakeService;
        DataContext = viewModel;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _windowStateService.RestoreWindowState(this);
        _trayIconService.Initialize(this);

        if (DataContext is MainViewModel viewModel)
        {
            viewModel.Initialize();
        }

        UpdateTopmostIcon();

        // 初始化并监听文件对话框重定向状态变化
        if (DataContext is MainViewModel vm)
        {
            // 初始化图标状态（与启动时默认开启的服务保持同步）
            UpdateRedirectIcon(vm.IsFileDialogRedirectActive);

            vm.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.IsFileDialogRedirectActive))
                {
                    UpdateRedirectIcon(vm.IsFileDialogRedirectActive);
                }
            };
        }

        // 播放窗口显示动画
        Opacity = 0;
        var fadeIn = new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300));
        BeginAnimation(OpacityProperty, fadeIn);
    }

    private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _windowStateService.SaveWindowState(this);
        _trayIconService.Dispose();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            var hitTestResult = VisualTreeHelper.HitTest((Border)sender, e.GetPosition((Border)sender));
            if (hitTestResult?.VisualHit != null)
            {
                var current = hitTestResult.VisualHit as DependencyObject;
                while (current != null)
                {
                    if (current is System.Windows.Controls.Button)
                    {
                        return;
                    }
                    current = VisualTreeHelper.GetParent(current);
                }
            }
            if (e.ClickCount == 2)
            {
                ToggleMaximize();
                return;
            }
            DragMove();
        }
    }

    private void ContentArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            var hitTestResult = VisualTreeHelper.HitTest((Border)sender, e.GetPosition((Border)sender));
            if (hitTestResult?.VisualHit != null)
            {
                var current = hitTestResult.VisualHit as DependencyObject;
                while (current != null)
                {
                    if (current is System.Windows.Controls.Button || current is System.Windows.Controls.Primitives.ScrollBar
                        || current is ContentControl || current is System.Windows.Controls.Image || current is TextBlock
                        || current is System.Windows.Controls.ItemsControl || current is System.Windows.Controls.ScrollViewer)
                    {
                        return;
                    }
                    current = VisualTreeHelper.GetParent(current);
                }
            }
            
            if (DataContext is MainViewModel viewModel && viewModel.Items.Any(i => i.IsSelected))
            {
                _isDragPossible = true;
                _dragStartPoint = e.GetPosition(this);
                return;
            }
            
            _isDragPossible = true;
            _dragStartPoint = e.GetPosition(this);
        }
    }

    private void ItemsHostGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        if (DataContext is not MainViewModel viewModel) return;

        // 用 OriginalSource 可靠地检测点击是否落在文件项上
        var source = e.OriginalSource as DependencyObject;
        while (source != null && source != ItemsHostGrid)
        {
            if (source is FrameworkElement fe && fe.DataContext is TrayItemViewModel)
            {
                // 点在文件上,不启动框选,交给 Item_MouseLeftButtonDown 处理
                return;
            }
            source = VisualTreeHelper.GetParent(source);
        }

        _isSelecting = true;
        _selectionStartPoint = e.GetPosition(ItemsHostGrid);
        
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
        {
            viewModel.DeselectAll();
            _preSelectedItems.Clear();
        }
        else
        {
            _preSelectedItems = viewModel.Items.Where(i => i.IsSelected).ToList();
        }

        SelectionRectangle.Visibility = Visibility.Visible;
        Canvas.SetLeft(SelectionRectangle, _selectionStartPoint.X);
        Canvas.SetTop(SelectionRectangle, _selectionStartPoint.Y);
        SelectionRectangle.Width = 0;
        SelectionRectangle.Height = 0;
        
        ItemsHostGrid.CaptureMouse();
        e.Handled = true;
    }

    private void ItemsHostGrid_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isSelecting || DataContext is not MainViewModel viewModel) return;

        var currentPoint = e.GetPosition(ItemsHostGrid);
        
        double left = Math.Min(_selectionStartPoint.X, currentPoint.X);
        double top = Math.Min(_selectionStartPoint.Y, currentPoint.Y);
        double width = Math.Abs(currentPoint.X - _selectionStartPoint.X);
        double height = Math.Abs(currentPoint.Y - _selectionStartPoint.Y);
        
        Canvas.SetLeft(SelectionRectangle, left);
        Canvas.SetTop(SelectionRectangle, top);
        SelectionRectangle.Width = width;
        SelectionRectangle.Height = height;
        
        var selectionRect = new Rect(left, top, width, height);
        
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            foreach (var item in viewModel.Items)
            {
                item.IsSelected = _preSelectedItems.Contains(item);
            }
        }
        else
        {
            viewModel.DeselectAll();
        }
        
        foreach (var item in viewModel.Items)
        {
            var container = ActiveItemsControl.ItemContainerGenerator.ContainerFromItem(item) as ContentPresenter;
            if (container == null) continue;

            var containerTopLeft = container.TranslatePoint(new System.Windows.Point(0, 0), ItemsHostGrid);
            var itemRect = new Rect(
                containerTopLeft,
                new System.Windows.Size(container.ActualWidth, container.ActualHeight));
            
            if (selectionRect.IntersectsWith(itemRect))
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    item.IsSelected = !_preSelectedItems.Contains(item);
                }
                else
                {
                    item.IsSelected = true;
                }
            }
        }
        
        e.Handled = true;
    }

    private void ItemsHostGrid_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isSelecting) return;

        _isSelecting = false;
        SelectionRectangle.Visibility = Visibility.Collapsed;
        if (ItemsHostGrid.IsMouseCaptured)
        {
            ItemsHostGrid.ReleaseMouseCapture();
        }
        _preSelectedItems.Clear();
        e.Handled = true;
    }

    private void BottomBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            var hitTestResult = VisualTreeHelper.HitTest((Border)sender, e.GetPosition((Border)sender));
            if (hitTestResult?.VisualHit != null)
            {
                var current = hitTestResult.VisualHit as DependencyObject;
                while (current != null)
                {
                    if (current is System.Windows.Controls.Button || current is System.Windows.Controls.TextBlock)
                    {
                        return;
                    }
                    current = VisualTreeHelper.GetParent(current);
                }
            }
            DragMove();
        }
    }

    private void TopmostButton_Click(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        UpdateTopmostIcon();
    }

    private void UpdateTopmostIcon()
    {
        if (TopmostIcon != null)
        {
            TopmostIcon.Text = Topmost ? "📌" : "📋";
        }
        if (TopmostButton != null)
        {
            TopmostButton.ToolTip = Topmost ? "取消置顶" : "置顶窗口";
        }
    }

    private void UpdateRedirectIcon(bool isActive)
    {
        if (RedirectIcon != null)
        {
            // 开启：绿色圆点 + 高亮；关闭：灰色圆点 + 暗淡
            RedirectIcon.Text = isActive ? "🟢" : "⭕";
            RedirectIcon.Foreground = isActive
                ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0xFF, 0xFF))
                : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x9C, 0xA3, 0xAF));
            RedirectIcon.Opacity = isActive ? 1.0 : 0.45;
            RedirectIcon.FontSize = isActive ? 12 : 11;
        }
        if (RedirectButton != null)
        {
            RedirectButton.ToolTip = isActive
                ? "🟢 已开启：外部软件打开文件对话框时，自动跳转到虚拟文件夹（点击关闭）"
                : "⭕ 已关闭：文件对话框使用系统默认位置（点击开启）";
        }
    }

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn)
        {
            var menu = btn.ContextMenu;
            if (menu != null)
            {
                menu.PlacementTarget = btn;
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
                menu.IsOpen = true;
            }
        }
    }

    private async void ImportFileMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            await viewModel.ImportFilesAsync();
        }
    }

    private async void ImportFolderMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            await viewModel.ImportFolderAsync();
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        ToggleMaximize();
    }

    private void ToggleMaximize()
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
        }
        else
        {
            WindowState = WindowState.Maximized;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.Application.Current.Shutdown();
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (MaximizeIcon != null)
        {
            MaximizeIcon.Text = WindowState == WindowState.Maximized ? "❐" : "□";
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Activate();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _isDragPossible = false;
        _dragStartItem = null;
    }

    private void Window_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
        {
            e.Effects = System.Windows.DragDropEffects.Copy;
        }
        else
        {
            e.Effects = System.Windows.DragDropEffects.None;
        }
        e.Handled = true;
    }

    private async void Window_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            var paths = _intakeService.ParseDroppedPaths(e.Data);
            if (paths.Any())
            {
                await viewModel.AddItems(paths);
            }
        }
    }

    private async void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (e.Key == Key.V)
                {
                    await viewModel.AddItemsFromClipboardAsync();
                        e.Handled = true;
                }
                else if (e.Key == Key.A)
                {
                    viewModel.SelectAll();
                    e.Handled = true;
                }
                else if (e.Key == Key.Z)
                {
                    await viewModel.UndoAsync();
                        e.Handled = true;
                }
                else if (e.Key == Key.C)
                {
                    viewModel.CopySelectedToClipboard();
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Delete)
            {
                await viewModel.RemoveItemsAsync();
                e.Handled = true;
            }
        }
    }

    private void Item_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is ContentControl ctrl && ctrl.DataContext is TrayItemViewModel item)
        {
            _dragStartItem = item;
            
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                // Ctrl+点击:切换该项选中状态(可选中也可取消)
                item.IsSelected = !item.IsSelected;
            }
            else
            {
                // 普通点击:
                // - 若点击的项未选中,清空其他,只选这一项
                // - 若点击的项已选中,保留当前多选(便于拖拽多个)
                if (!item.IsSelected)
                {
                    if (DataContext is MainViewModel viewModel)
                    {
                        viewModel.DeselectAll();
                    }
                    item.IsSelected = true;
                }
            }
            _isDragPossible = true;
            _dragStartPoint = e.GetPosition(this);
            e.Handled = true;
        }
    }

    private System.Windows.Controls.ItemsControl ActiveItemsControl =>
        (DataContext is MainViewModel vm && vm.CurrentViewMode == ViewMode.List) ? ListItemsControl : ItemsControl;

    private void Item_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        // 列表视图的 hover 由 XAML Style Trigger 处理，跳过
        if (DataContext is MainViewModel vm && vm.CurrentViewMode == ViewMode.List) return;

        if (sender is ContentControl ctrl && ctrl.DataContext is TrayItemViewModel item && !item.IsSelected)
        {
            var border = FindVisualChild<Border>(ctrl).FirstOrDefault(b => b.Name == "ItemBorder");
            if (border != null)
            {
                border.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x94, 0xA3, 0xB8));
                border.BorderThickness = new Thickness(1.5);
            }
        }
    }

    private void Item_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        // 列表视图的 hover 由 XAML Style Trigger 处理，跳过
        if (DataContext is MainViewModel vm && vm.CurrentViewMode == ViewMode.List) return;

        if (sender is ContentControl ctrl && ctrl.DataContext is TrayItemViewModel item && !item.IsSelected)
        {
            var border = FindVisualChild<Border>(ctrl).FirstOrDefault(b => b.Name == "ItemBorder");
            if (border != null)
            {
                border.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE2, 0xE5, 0xEA));
                border.BorderThickness = new Thickness(1);
            }
        }
    }

    private void Item_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is ContentControl ctrl && ctrl.DataContext is TrayItemViewModel item)
        {
            if (DataContext is MainViewModel viewModel)
            {
                viewModel.OpenItem(item);
            }
            e.Handled = true;
        }
    }

    private void Item_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is ContentControl ctrl && ctrl.DataContext is TrayItemViewModel item)
        {
            ShowItemContextMenu(item, ctrl);
            e.Handled = true;
        }
    }

    private void ShowItemContextMenu(TrayItemViewModel item, ContentControl placementTarget)
    {
        var contextMenu = new ContextMenu();
        var viewModel = (MainViewModel)DataContext;
        var selectedCount = viewModel.Items.Count(i => i.IsSelected);
        
        // 如果有多个选中项，显示批量操作
        if (selectedCount > 1)
        {
            contextMenu.Items.Add(new MenuItem { Header = $"批量操作 ({selectedCount} 个文件)", IsEnabled = false });
            contextMenu.Items.Add(new Separator());
            contextMenu.Items.Add(new MenuItem 
            { 
                Header = "复制选中文件路径", 
                Command = viewModel.CopySelectedToClipboardCommand 
            });
            contextMenu.Items.Add(new Separator());
            var batchRemoveItem = new MenuItem { Header = "移除选中文件" };
            batchRemoveItem.Click += async (s, e) => 
            {
                await viewModel.RemoveItemsAsync();
            };
            contextMenu.Items.Add(batchRemoveItem);
        }
        else
        {
            // 单文件操作
            contextMenu.Items.Add(new MenuItem { Header = "打开", Command = viewModel.OpenItemCommand, CommandParameter = item });
            contextMenu.Items.Add(new MenuItem { Header = "在资源管理器中定位", Command = viewModel.LocateInExplorerCommand, CommandParameter = item });
            contextMenu.Items.Add(new MenuItem { Header = "复制路径", Command = viewModel.CopySelectedToClipboardCommand });
            contextMenu.Items.Add(new Separator());
            var removeItem = new MenuItem { Header = "移除" };
            removeItem.Click += async (s, e) => 
            {
                await viewModel.RemoveItemAsync(item);
            };
            contextMenu.Items.Add(removeItem);
        }

        contextMenu.PlacementTarget = placementTarget;
        contextMenu.IsOpen = true;
    }

    private void Window_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_isSelecting)
        {
            return;
        }

        if (e.LeftButton == MouseButtonState.Pressed && _isDragPossible && DataContext is MainViewModel viewModel)
        {
            var currentPoint = e.GetPosition(this);
            var delta = currentPoint - _dragStartPoint;
            if (Math.Abs(delta.X) > SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(delta.Y) > SystemParameters.MinimumVerticalDragDistance)
            {
                _isDragPossible = false;
                List<string> selectedPaths;

                // 拖拽时统一取所有选中的有效文件
                var selectedItems = viewModel.Items.Where(i => i.IsSelected && i.IsValid).ToList();

                if (selectedItems.Any())
                {
                    selectedPaths = selectedItems.Select(i => i.OriginalPath).ToList();
                }
                else if (_dragStartItem != null && _dragStartItem.IsValid)
                {
                    // 没有选中项时,取拖拽起始项
                    selectedPaths = new List<string> { _dragStartItem.OriginalPath };
                }
                else
                {
                    selectedPaths = new List<string>();
                }

                if (selectedPaths.Any())
                {
                    var data = new System.Windows.DataObject();
                    data.SetData(System.Windows.DataFormats.FileDrop, selectedPaths.ToArray());
                    System.Windows.DragDrop.DoDragDrop(this, data, System.Windows.DragDropEffects.Copy);
                }
            }
        }
        else if (e.LeftButton == MouseButtonState.Released)
        {
            _isDragPossible = false;
            _dragStartItem = null;
        }
    }

    // 查找视觉树中的子元素
    private static IEnumerable<T> FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent == null) yield break;
        
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typedChild)
            {
                yield return typedChild;
            }
            foreach (var descendant in FindVisualChild<T>(child))
            {
                yield return descendant;
            }
        }
    }
}
