using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace TVLR_Selain_3;

public partial class MainWindow : Window
{
    private static readonly string[] BaseColumnHeaders =
    {
        "", "Päivä", "Kello", "Kesto", "Kanava", "📄", "Nimi", "Tekstitys", "Selostus", "Toimitus"
    };

    private static readonly string[] ColumnSortKeys =
    {
        "weekday", "date", "time", "duration", "channel", "desc", "name", "teks", "selo", "teki"
    };

    private static readonly Func<DataGrid, Vector, bool>? DataGridUpdateScrollDelegate =
        (Func<DataGrid, Vector, bool>?)typeof(DataGrid).GetMethod("UpdateScroll", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.CreateDelegate(typeof(Func<DataGrid, Vector, bool>));

    private static readonly Func<DataGrid, double>? DataGridGetHorizontalOffsetDelegate =
        (Func<DataGrid, double>?)typeof(DataGrid).GetProperty("HorizontalOffset", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.GetGetMethod(true)
            ?.CreateDelegate(typeof(Func<DataGrid, double>));

    private static readonly Func<DataGrid, double, bool>? DataGridUpdateHorizontalOffsetDelegate =
        (Func<DataGrid, double, bool>?)typeof(DataGrid).GetMethod("UpdateHorizontalOffset", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.CreateDelegate(typeof(Func<DataGrid, double, bool>));
    private Valilehti? _draggedTab;
    private Point _dragStartPos;
    private bool _isDraggingTab;

    private string _pvmPuskuri = "";
    private readonly DispatcherTimer _pvmTimer = new() { Interval = TimeSpan.FromMilliseconds(800) };
    
    private bool _isAutoScrolling;
    private Point _autoScrollOrigin;
    private long _autoScrollStartTime;
    private double _autoScrollSpeedY;
    private readonly DispatcherTimer _autoScrollTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private ScrollBar? _gridVerticalScrollBar;
    private ScrollBar? _gridHorizontalScrollBar;
    private double? _pendingNavHorizontalOffset;
    private double? _pendingPointerHorizontalOffset;
    private IPointer? _capturedPointer;
    private readonly HashSet<InputElement> _kanavatKeyHosts = new();
    private CalendarDatePicker? _kalenteriSuljettuNappaimistolla;
    private long _lastCalendarClosedTick;
    private bool _skipNextFlyoutAutoFocus;
    private DataGridColumn? _focusedHeaderColumn;
    private DataGridColumn? _sortFromHeaderColumn;

    private static readonly FieldInfo? CalendarDatePickerCalendarField =
        typeof(CalendarDatePicker).GetField("_calendar", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? CalendarDatePickerTextBoxField =
        typeof(CalendarDatePicker).GetField("_textBox", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? CalendarDatePickerPopupField =
        typeof(CalendarDatePicker).GetField("_popUp", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly Func<DataGridColumnHeader, DataGridColumn?>? DataGridHeaderOwningColumnDelegate =
        (Func<DataGridColumnHeader, DataGridColumn?>?)typeof(DataGridColumnHeader)
            .GetProperty("OwningColumn", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)
            ?.GetGetMethod(true)
            ?.CreateDelegate(typeof(Func<DataGridColumnHeader, DataGridColumn?>));
    
    
    private static readonly double[] BaseColumnWidths = { 62, 118, 78, 94, 134, 48, 500, 105, 105, 320 };

    public MainWindow()
    {
        InitializeComponent();

        var asetukset = SovellusAsetukset.Instance;
        if (asetukset.IkkunaLeveys >= 400 && asetukset.IkkunaKorkeus >= 300)
        {
            Width = asetukset.IkkunaLeveys;
            Height = asetukset.IkkunaKorkeus;
        }
        if (asetukset.IkkunaTila == 1)
        {
            WindowState = WindowState.Maximized;
        }

        var vmInstance = new MainWindowViewModel();
        vmInstance.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(MainWindowViewModel.CurrentSort) or nameof(MainWindowViewModel.SortDescending))
            {
                Dispatcher.UIThread.Post(() => PaivitaSarakeOtsikot(vmInstance.CurrentSort, vmInstance.SortDescending));
            }
        };
        DataContext = vmInstance;

        _pvmTimer.Tick += (_, __) =>
        {
            _pvmTimer.Stop();
            _pvmPuskuri = "";
        };

        _autoScrollTimer.Tick += AutoScrollTimer_Tick;
        
        OhjelmaGrid.AddHandler(InputElement.PointerWheelChangedEvent, OhjelmaGrid_PointerWheelChanged, RoutingStrategies.Tunnel);
        OhjelmaGrid.AddHandler(InputElement.PointerPressedEvent, OhjelmaGrid_PointerPressed, RoutingStrategies.Tunnel);
        OhjelmaGrid.AddHandler(InputElement.PointerPressedEvent, OhjelmaGrid_PostPointerPressed, RoutingStrategies.Bubble, handledEventsToo: true);
        OhjelmaGrid.AddHandler(InputElement.KeyDownEvent, OhjelmaGrid_PreviewKeyDown, RoutingStrategies.Tunnel);
        OhjelmaGrid.AddHandler(InputElement.KeyDownEvent, OhjelmaGrid_PostKeyDown, RoutingStrategies.Bubble, handledEventsToo: true);

        AddHandler(InputElement.PointerMovedEvent, Window_PointerMoved, RoutingStrategies.Tunnel);
        AddHandler(InputElement.PointerReleasedEvent, Window_PointerReleased, RoutingStrategies.Tunnel);
        AddHandler(InputElement.PointerPressedEvent, Window_PointerPressed, RoutingStrategies.Tunnel);
        AddHandler(InputElement.KeyDownEvent, MainWindow_PreviewKeyDown, RoutingStrategies.Tunnel);

        cmbToimitus.AddHandler(InputElement.KeyDownEvent, CmbToimitus_KeyDown, RoutingStrategies.Tunnel);
        cmbToimitusFlyout.AddHandler(InputElement.KeyDownEvent, CmbToimitus_KeyDown, RoutingStrategies.Tunnel);

        AlustaKalenteri(dtpPaiva);
        AlustaKalenteri(dtpAlku);
        AlustaKalenteri(dtpLoppu);
        AlustaKalenteri(dtpAlkuFlyout);
        AlustaKalenteri(dtpLoppuFlyout);

        if (btnKanavat.Flyout is Flyout fl)
        {
            if (fl.Content is InputElement sv)
            {
                if (_kanavatKeyHosts.Add(sv))
                {
                    sv.AddHandler(InputElement.KeyDownEvent, KanavatFlyout_KeyDown, RoutingStrategies.Tunnel);
                }
            }
            fl.Opened += (_, _) =>
            {
                if (fl.Content is Visual vis)
                {
                    if (vis.FindAncestorOfType<FlyoutPresenter>() is InputElement presenter && _kanavatKeyHosts.Add(presenter))
                    {
                        presenter.AddHandler(InputElement.KeyDownEvent, KanavatFlyout_KeyDown, RoutingStrategies.Tunnel);
                    }
                    if (TopLevel.GetTopLevel(vis) is InputElement tl && _kanavatKeyHosts.Add(tl))
                    {
                        tl.AddHandler(InputElement.KeyDownEvent, KanavatFlyout_KeyDown, RoutingStrategies.Tunnel);
                    }
                }

                Dispatcher.UIThread.Post(() =>
                {
                    if (fl.Content is Visual contentVis)
                    {
                        if (contentVis.FindAncestorOfType<FlyoutPresenter>() is InputElement presenter && _kanavatKeyHosts.Add(presenter))
                        {
                            presenter.AddHandler(InputElement.KeyDownEvent, KanavatFlyout_KeyDown, RoutingStrategies.Tunnel);
                        }
                        if (TopLevel.GetTopLevel(contentVis) is InputElement tl && _kanavatKeyHosts.Add(tl))
                        {
                            tl.AddHandler(InputElement.KeyDownEvent, KanavatFlyout_KeyDown, RoutingStrategies.Tunnel);
                        }

                        var firstCb = contentVis.GetVisualDescendants().OfType<CheckBox>().FirstOrDefault();
                        if (firstCb != null)
                        {
                            var popupTop = TopLevel.GetTopLevel(firstCb);
                            popupTop?.FocusManager?.Focus(firstCb, NavigationMethod.Directional);
                            if (!firstCb.IsFocused)
                            {
                                firstCb.Focus(NavigationMethod.Directional);
                            }
                            firstCb.BringIntoView();
                        }
                    }
                }, DispatcherPriority.Loaded);
            };
        }

        if (btnLisaSuodattimet.Flyout is Flyout flLisa)
        {
            flLisa.Opened += (_, __) =>
            {
                if (_skipNextFlyoutAutoFocus)
                {
                    _skipNextFlyoutAutoFocus = false;
                    return;
                }
                Dispatcher.UIThread.Post(() =>
                {
                    var firstCtrl = (flLisa.Content as Visual)?.GetVisualDescendants()
                        .OfType<InputElement>()
                        .FirstOrDefault(x => x.Focusable && x.IsEffectivelyVisible);
                    firstCtrl?.Focus();
                }, DispatcherPriority.Input);
            };
            flLisa.Closed += (s, e) =>
            {
                if (this.IsActive && !txtHaku.IsFocused)
                {
                    Dispatcher.UIThread.Post(PalautaFokusOhjelmalistaan, DispatcherPriority.Input);
                }
            };
        }

        pnlValilehtiRivi.SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width > 50)
            {
                svValilehdet.MaxWidth = Math.Max(100, e.NewSize.Width - 38);
            }
        };

        svValilehdet.AddHandler(InputElement.PointerWheelChangedEvent, (_, e) =>
        {
            if (svValilehdet.ScrollBarMaximum.X > 0.5)
            {
                double delta = Math.Abs(e.Delta.Y) > Math.Abs(e.Delta.X) ? e.Delta.Y : e.Delta.X;
                if (Math.Abs(delta) > 0.001)
                {
                    double nextX = Math.Clamp(svValilehdet.Offset.X - delta * 56.0, 0, svValilehdet.ScrollBarMaximum.X);
                    svValilehdet.Offset = new Vector(nextX, svValilehdet.Offset.Y);
                    e.Handled = true;
                }
            }
        }, RoutingStrategies.Tunnel);

        lstValilehdet.SelectionChanged += (_, _) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                int idx = lstValilehdet.SelectedIndex;
                if (idx >= 0)
                {
                    var container = lstValilehdet.ContainerFromIndex(idx);
                    container?.BringIntoView();
                }
            }, DispatcherPriority.Loaded);
        };

        SizeChanged += (_, e) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.OnkoKompaktiTila = e.NewSize.Width < 1500;
            }

            if (WindowState == WindowState.Normal && e.NewSize.Width >= 400 && e.NewSize.Height >= 300)
            {
                SovellusAsetukset.Instance.IkkunaLeveys = Math.Round(e.NewSize.Width);
                SovellusAsetukset.Instance.IkkunaKorkeus = Math.Round(e.NewSize.Height);
            }
        };

        Deactivated += (_, __) =>
        {
            if (_isAutoScrolling) StopAutoScroll();
        };

        Loaded += async (_, __) =>
        {
            if (Avalonia.Controls.Design.IsDesignMode) return;

            if (DataContext is MainWindowViewModel vmInit)
            {
                vmInit.OnkoKompaktiTila = Bounds.Width < 1500;
                PaivitaSarakeOtsikot(vmInit.CurrentSort, vmInit.SortDescending);
            }

            LaskeOletusSarakeLeveydet();
            if (SovellusAsetukset.Instance.AutomaattinenSarakeLeveys)
            {
                AjoitaSarakeSovitus();
            }

            SovellusAsetukset.Instance.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(SovellusAsetukset.AutomaattinenSarakeLeveys) &&
                    SovellusAsetukset.Instance.AutomaattinenSarakeLeveys)
                {
                    AjoitaSarakeSovitus();
                }
            };

            OhjelmaGrid.SizeChanged += (_, e) =>
            {
                if (SovellusAsetukset.Instance.AutomaattinenSarakeLeveys &&
                    Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 1.0)
                {
                    AjoitaSarakeSovitus();
                }
            };

            if (SovellusAsetukset.Instance.AutoPaivitys)
            {
                await Task.Delay(5500);
                if (DataContext is MainWindowViewModel vm)
                {
                    await vm.TarkistaPaivityksetAsync(
                        vahvistaKysely: (viesti, otsikko) => ShowMessageBoxAsync(otsikko, viesti, isYesNo: true),
                        naytaViesti: (viesti, otsikko) => _ = ShowMessageBoxAsync(otsikko, viesti, isYesNo: false),
                        manuaalinen: false
                    );
                }
            }
        };
    }

    private void OhjelmaGrid_PointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (DataContext is MainWindowViewModel vm)
            {
                if (e.Delta.Y > 0)
                {
                    vm.SuurennaFonttikokoa();
                }
                else if (e.Delta.Y < 0)
                {
                    vm.PienennaFonttikokoa();
                }

                e.Handled = true;
            }
        }
    }

    private int GetHitColumnIndex(Visual? hitSource, Point clickPos)
    {
        var row = hitSource as DataGridRow ?? hitSource?.FindAncestorOfType<DataGridRow>();
        if (row != null)
        {
            double x = clickPos.X;
            double currentX = 0;
            for (int i = 0; i < OhjelmaGrid.Columns.Count; i++)
            {
                var col = OhjelmaGrid.Columns[i];
                if (!col.IsVisible) continue;
                currentX += col.ActualWidth;
                if (x <= currentX)
                {
                    return i;
                }
            }
        }
        return -1;
    }

    private void PaivitaSarakeOtsikot(string sortKey, bool descending)
    {
        int count = Math.Min(OhjelmaGrid.Columns.Count, BaseColumnHeaders.Length);
        for (int i = 0; i < count; i++)
        {
            string baseHeader = BaseColumnHeaders[i];
            if (ColumnSortKeys[i] == sortKey)
            {
                string arrow = descending ? "▼" : "▲";
                OhjelmaGrid.Columns[i].Header = string.IsNullOrEmpty(baseHeader)
                    ? arrow
                    : $"{baseHeader} {arrow}";
            }
            else
            {
                OhjelmaGrid.Columns[i].Header = baseHeader;
            }
        }
    }

    private static string GetCellTextByColumnIndex(TvlrRow row, int colIndex) => colIndex switch
    {
        0 => row.VkopvStr,
        1 => row.PaivaStr,
        2 => row.KelloStr,
        3 => row.KestoStr,
        4 => row.VerkkoNimi,
        5 => row.TIETOJA,
        6 => row.Nimi,
        7 => row.TEKS,
        8 => row.SELO,
        9 => row.TEKI,
        _ => row.Nimi
    };

    private async void OhjelmaGrid_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(OhjelmaGrid);

        // Hiiren keskinäppäin
        if (point.Properties.IsMiddleButtonPressed)
        {
            if (_isAutoScrolling)
            {
                StopAutoScroll();
                e.Handled = true;
                return;
            }

            // Keskinäppäimen klikkaus päivämääräsarakkeessa avaa päivän ja kanavan uuteen välilehteen
            var hitVisual = e.Source as Visual;
            bool isHeaderClick = hitVisual is DataGridColumnHeader || hitVisual?.FindAncestorOfType<DataGridColumnHeader>() != null;
            var rowVisual = isHeaderClick ? null : (hitVisual as DataGridRow ?? hitVisual?.FindAncestorOfType<DataGridRow>());
            if (rowVisual?.DataContext is TvlrRow midRow && DataContext is MainWindowViewModel midVm)
            {
                var midPos = e.GetPosition(rowVisual);
                int midColIndex = GetHitColumnIndex(rowVisual, midPos);
                if (midColIndex == 0 || midColIndex == 1)
                {
                    midVm.AvaaKanavaJaPaivaUudellaValilehdella(midRow.VerkkoNimi, midRow.Paiva.Date, midRow.DOCN);
                    e.Handled = true;
                    return;
                }
            }

            StartAutoScroll(e.GetPosition(this), e.Pointer);
            e.Handled = true;
            return;
        }

        if (_isAutoScrolling)
        {
            StopAutoScroll();
            e.Handled = true;
            return;
        }

        if (point.Properties.IsRightButtonPressed)
        {
            var hitVisual = e.Source as Visual;
            var rowVisual = hitVisual as DataGridRow ?? hitVisual?.FindAncestorOfType<DataGridRow>();
            var row = (rowVisual?.DataContext as TvlrRow) ?? (OhjelmaGrid.SelectedItem as TvlrRow);

            if (row != null)
            {
                int colIndex = -1;
                if (rowVisual != null)
                {
                    var pos = e.GetPosition(rowVisual);
                    colIndex = GetHitColumnIndex(rowVisual, pos);
                }

                if (colIndex < 0 && OhjelmaGrid.CurrentColumn != null)
                {
                    colIndex = OhjelmaGrid.Columns.IndexOf(OhjelmaGrid.CurrentColumn);
                }

                if (colIndex >= 0 && colIndex < OhjelmaGrid.Columns.Count)
                {
                    string textToCopy = GetCellTextByColumnIndex(row, colIndex);

                    if (!string.IsNullOrEmpty(textToCopy))
                    {
                        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                        if (clipboard != null)
                        {
                            await clipboard.SetTextAsync(textToCopy);
                            if (DataContext is MainWindowViewModel vm)
                            {
                                vm.StatusTeksti = $"Kopioitu leikepöydälle: {textToCopy}";
                            }
                        }
                    }
                }
            }
            return;
        }

        if (point.Properties.IsLeftButtonPressed)
        {
            var hitVis = e.Source as Visual;
            if (hitVis is DataGridRow || hitVis?.FindAncestorOfType<DataGridRow>() != null)
            {
                _pendingPointerHorizontalOffset = GetGridHorizontalOffset();
            }
        }
    }

    private void OhjelmaGrid_PostPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_pendingPointerHorizontalOffset is double prevOffset)
        {
            _pendingPointerHorizontalOffset = null;
            KorjaaVaakaVieritysNavigoinninJalkeen(prevOffset);
        }
    }

    private double GetGridHorizontalOffset()
    {
        if (OhjelmaGrid == null) return 0;
        if (DataGridGetHorizontalOffsetDelegate != null)
            return DataGridGetHorizontalOffsetDelegate(OhjelmaGrid);

        _gridHorizontalScrollBar ??= OhjelmaGrid.GetVisualDescendants()
            .OfType<ScrollBar>()
            .FirstOrDefault(sb => sb.Name == "PART_HorizontalScrollbar" || sb.Orientation == Orientation.Horizontal);
        return _gridHorizontalScrollBar?.Value ?? 0;
    }

    private void SetGridHorizontalOffset(double offset)
    {
        if (OhjelmaGrid == null) return;
        double clamped = Math.Max(0, offset);
        if (DataGridUpdateHorizontalOffsetDelegate != null)
        {
            DataGridUpdateHorizontalOffsetDelegate(OhjelmaGrid, clamped);
            return;
        }

        _gridHorizontalScrollBar ??= OhjelmaGrid.GetVisualDescendants()
            .OfType<ScrollBar>()
            .FirstOrDefault(sb => sb.Name == "PART_HorizontalScrollbar" || sb.Orientation == Orientation.Horizontal);
        if (_gridHorizontalScrollBar != null)
        {
            _gridHorizontalScrollBar.Value = Math.Clamp(clamped, _gridHorizontalScrollBar.Minimum, _gridHorizontalScrollBar.Maximum);
        }
    }

    private bool TryGetColumnHorizontalBounds(DataGridColumn targetCol, out double colLeft, out double colRight)
    {
        colLeft = 0;
        colRight = 0;
        if (OhjelmaGrid == null || !targetCol.IsVisible) return false;

        int targetDisplay = targetCol.DisplayIndex;
        double left = 0;
        foreach (var col in OhjelmaGrid.Columns)
        {
            if (!col.IsVisible) continue;
            if (col.DisplayIndex < targetDisplay)
            {
                left += col.ActualWidth > 0 ? col.ActualWidth : (col.Width.IsAbsolute ? col.Width.Value : 0);
            }
        }

        double width = targetCol.ActualWidth > 0 ? targetCol.ActualWidth : (targetCol.Width.IsAbsolute ? targetCol.Width.Value : 0);
        colLeft = left;
        colRight = left + width;
        return true;
    }

    /// <summary>
    /// Estää Avalonian DataGridiä vierittämästä näkymää tarpeettomasti oikealle silloin, kun
    /// aktiivisen sarakkeen (esim. leveän Nimi-sarakkeen) alkuosa on jo näkyvissä.
    /// </summary>
    private void KorjaaVaakaVieritysNavigoinninJalkeen(double prevOffset)
    {
        if (OhjelmaGrid == null) return;

        double currentOffset = GetGridHorizontalOffset();
        if (Math.Abs(currentOffset - prevOffset) < 0.5) return;

        var currentCol = OhjelmaGrid.CurrentColumn;
        if (currentCol == null) return;
        if (!TryGetColumnHorizontalBounds(currentCol, out double colLeft, out double colRight)) return;

        _gridVerticalScrollBar ??= OhjelmaGrid.GetVisualDescendants()
            .OfType<ScrollBar>()
            .FirstOrDefault(sb => sb.Name == "PART_VerticalScrollbar" || sb.Orientation == Orientation.Vertical);
        double vScrollWidth = (_gridVerticalScrollBar != null && _gridVerticalScrollBar.IsVisible && _gridVerticalScrollBar.Bounds.Width > 0)
            ? _gridVerticalScrollBar.Bounds.Width
            : 18.0;
        double viewportWidth = OhjelmaGrid.Bounds.Width - vScrollWidth - 2.0;
        if (viewportWidth <= 80.0) return;

        double colWidth = colRight - colLeft;
        double visibleFromLeft = (prevOffset + viewportWidth) - colLeft;
        double minVisibleNeeded = Math.Min(colWidth, 80.0);

        if (colLeft >= prevOffset - 1.0 && visibleFromLeft >= minVisibleNeeded - 1.0)
        {
            SetGridHorizontalOffset(prevOffset);
        }
    }

    private void Window_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);

        // Hiiren keskinäppäin
        if (point.Properties.IsMiddleButtonPressed)
        {
            if (_isAutoScrolling)
            {
                StopAutoScroll();
                e.Handled = true;
                return;
            }

            // OhjelmaGrid käsittelee oman keskinäppäimensä (päivämäärän avaus uuteen välilehteen tai autoscroll)
            if (e.Source is Visual hitVis &&
                (ReferenceEquals(hitVis, OhjelmaGrid) || hitVis.FindAncestorOfType<DataGrid>() == OhjelmaGrid))
            {
                return;
            }

            StartAutoScroll(e.GetPosition(this), e.Pointer);
            e.Handled = true;
            return;
        }

        if (_isAutoScrolling)
        {
            StopAutoScroll();
            e.Handled = true;
        }
    }

    private void Window_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_isAutoScrolling && e.InitialPressMouseButton == MouseButton.Middle)
        {
            if (Environment.TickCount64 - _autoScrollStartTime > 250)
            {
                StopAutoScroll();
                e.Handled = true;
            }
        }
    }

    private void Window_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (_isAutoScrolling)
        {
            var currentPos = e.GetPosition(this);
            double dy = currentPos.Y - _autoScrollOrigin.Y;
            const double deadzone = 8.0;

            if (Math.Abs(dy) <= deadzone)
            {
                _autoScrollSpeedY = 0;
            }
            else
            {
                double dist = dy > 0 ? (dy - deadzone) : (dy + deadzone);
                double absDist = Math.Abs(dist);
                double speed = (absDist * 0.15) + Math.Pow(absDist / 18.0, 1.45) * 1.6;
                double clampedSpeed = Math.Clamp(speed, 0.5, 160.0);
                _autoScrollSpeedY = Math.Sign(dist) * clampedSpeed;
            }
        }
    }

    private void StartAutoScroll(Point pos, IPointer? pointer)
    {
        _isAutoScrolling = true;
        _autoScrollOrigin = pos;
        _autoScrollStartTime = Environment.TickCount64;
        _autoScrollSpeedY = 0;

        _capturedPointer = pointer;
        try { _capturedPointer?.Capture(this); } catch { }

        _gridVerticalScrollBar ??= OhjelmaGrid.GetVisualDescendants()
            .OfType<ScrollBar>()
            .FirstOrDefault(sb => sb.Name == "PART_VerticalScrollbar" || sb.Orientation == Orientation.Vertical);

        Canvas.SetLeft(AutoScrollIndicator, pos.X - 16);
        Canvas.SetTop(AutoScrollIndicator, pos.Y - 16);
        AutoScrollIndicator.IsVisible = true;

        Cursor = new Cursor(StandardCursorType.SizeNorthSouth);
        _autoScrollTimer.Start();
    }

    private void StopAutoScroll()
    {
        if (!_isAutoScrolling) return;
        _isAutoScrolling = false;
        _autoScrollTimer.Stop();
        _autoScrollSpeedY = 0;

        try { _capturedPointer?.Capture(null); } catch { }
        _capturedPointer = null;

        AutoScrollIndicator.IsVisible = false;
        Cursor = Cursor.Default;
    }

    private void AutoScrollTimer_Tick(object? sender, EventArgs e)
    {
        if (!_isAutoScrolling)
        {
            _autoScrollTimer.Stop();
            return;
        }

        if (Math.Abs(_autoScrollSpeedY) < 0.05) return;

        if (DataGridUpdateScrollDelegate != null && OhjelmaGrid != null)
        {
            DataGridUpdateScrollDelegate(OhjelmaGrid, new Vector(0, -_autoScrollSpeedY));
        }
        else if (OhjelmaGrid != null)
        {
            _gridVerticalScrollBar ??= OhjelmaGrid.GetVisualDescendants()
                .OfType<ScrollBar>()
                .FirstOrDefault(sb => sb.Name == "PART_VerticalScrollbar" || sb.Orientation == Orientation.Vertical);

            if (_gridVerticalScrollBar != null && _gridVerticalScrollBar.Maximum > _gridVerticalScrollBar.Minimum)
            {
                double currentVal = _gridVerticalScrollBar.Value;
                double targetVal = Math.Clamp(currentVal + _autoScrollSpeedY, _gridVerticalScrollBar.Minimum, _gridVerticalScrollBar.Maximum);
                if (Math.Abs(targetVal - currentVal) > 0.01)
                {
                    _gridVerticalScrollBar.Value = targetVal;
                }
            }
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (DataContext is MainWindowViewModel vm)
        {
            vm.PropertyChanged += (_, ev) =>
            {
                if (ev.PropertyName == nameof(MainWindowViewModel.HakutuloksetFonttikoko))
                {
                    PaivitaSarakkeidenLeveydet(vm.HakutuloksetFonttikoko);
                }
            };

            vm.PyydaSkrollaus += (row) =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (OhjelmaGrid == null) return;
                    if (DataContext is MainWindowViewModel vm2 && !ReferenceEquals(vm2.ValittuOhjelma, row)) return;

                    var headerCol = _sortFromHeaderColumn;
                    _sortFromHeaderColumn = null;

                    OhjelmaGrid.SelectedItem = row;
                    AsetaOletusSarakeJosTarpeen();

                    DataGridColumn scrollCol = OhjelmaGrid.Columns[0];
                    if (headerCol != null && headerCol.IsVisible && TryGetColumnHorizontalBounds(headerCol, out double hLeft, out _))
                    {
                        double offset = GetGridHorizontalOffset();
                        if (hLeft > offset + 1)
                        {
                            scrollCol = headerCol;
                        }
                    }

                    OhjelmaGrid.ScrollIntoView(row, scrollCol);

                    if (headerCol != null)
                    {
                        var targetHeader = HaeNakyvatSarakeOtsikot().FirstOrDefault(h => ReferenceEquals(HaeOtsikonSarake(h), headerCol));
                        if (targetHeader != null)
                        {
                            FokusoiSarakeOtsikko(targetHeader, fullRightScroll: false);
                        }
                    }
                }, DispatcherPriority.Loaded);
            };

            vm.KorostusMuuttui += () =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (OhjelmaGrid == null) return;
                    foreach (var dgRow in OhjelmaGrid.GetVisualDescendants().OfType<DataGridRow>())
                    {
                        if (dgRow.DataContext is TvlrRow r && r.OnkoKorostettu)
                        {
                            if (!dgRow.Classes.Contains("highlighted-row"))
                                dgRow.Classes.Add("highlighted-row");
                        }
                        else
                        {
                            dgRow.Classes.Remove("highlighted-row");
                        }
                    }
                }, DispatcherPriority.Render);
            };
        }
    }

    private double _lastScaleFontSize = 13.0;
    private bool _pendingColumnResize;

    private void AjoitaSarakeSovitus()
    {
        if (_pendingColumnResize) return;
        _pendingColumnResize = true;
        Dispatcher.UIThread.Post(() =>
        {
            _pendingColumnResize = false;
            SovitaSarakeLeveydetIkkunaan();
        }, DispatcherPriority.Render);
    }

    private void PaivitaSarakkeidenLeveydet(double fontSize)
    {
        if (OhjelmaGrid == null || OhjelmaGrid.Columns.Count < BaseColumnWidths.Length) return;

        double scale = fontSize / _lastScaleFontSize;
        _lastScaleFontSize = fontSize;

        for (int i = 0; i < BaseColumnWidths.Length; i++)
        {
            var col = OhjelmaGrid.Columns[i];

            double currentW = col.ActualWidth > 0 ? col.ActualWidth : (col.Width.IsAbsolute ? col.Width.Value : BaseColumnWidths[i]);
            if (currentW > 0)
            {
                double w = Math.Max(25, Math.Round(currentW * scale));
                col.Width = new DataGridLength(w, DataGridLengthUnitType.Pixel);
            }
        }

        if (SovellusAsetukset.Instance.AutomaattinenSarakeLeveys)
        {
            AjoitaSarakeSovitus();
        }
    }

    private void LaskeOletusSarakeLeveydet()
    {
        if (OhjelmaGrid == null || OhjelmaGrid.Columns.Count < BaseColumnWidths.Length) return;

        double fontSize = SovellusAsetukset.Instance.HakutuloksetFonttikoko;
        _lastScaleFontSize = fontSize;
        double scale = Math.Max(1.0, fontSize / 13.0);

        for (int i = 0; i < BaseColumnWidths.Length; i++)
        {
            double w = Math.Round(BaseColumnWidths[i] * scale);
            OhjelmaGrid.Columns[i].Width = new DataGridLength(w, DataGridLengthUnitType.Pixel);
        }

        if (SovellusAsetukset.Instance.AutomaattinenSarakeLeveys)
        {
            SovitaSarakeLeveydetIkkunaan();
        }
    }

    private void SovitaSarakeLeveydetIkkunaan()
    {
        if (!SovellusAsetukset.Instance.AutomaattinenSarakeLeveys) return;
        if (OhjelmaGrid == null || OhjelmaGrid.Columns.Count < BaseColumnWidths.Length) return;

        double gridWidth = OhjelmaGrid.Bounds.Width > 0 ? OhjelmaGrid.Bounds.Width : Bounds.Width - 20;
        _gridVerticalScrollBar ??= OhjelmaGrid.GetVisualDescendants()
            .OfType<ScrollBar>()
            .FirstOrDefault(sb => sb.Name == "PART_VerticalScrollbar" || sb.Orientation == Orientation.Vertical);
        double vScrollW = (_gridVerticalScrollBar != null && _gridVerticalScrollBar.IsVisible && _gridVerticalScrollBar.Bounds.Width > 0)
            ? _gridVerticalScrollBar.Bounds.Width
            : 18.0;

        double targetTotal = gridWidth - vScrollW - 2.0;
        if (targetTotal <= 200) return;

        double otherTotal = 0;
        for (int i = 0; i < OhjelmaGrid.Columns.Count; i++)
        {
            if (i == 6 || i == 9) continue;
            var col = OhjelmaGrid.Columns[i];
            if (!col.IsVisible) continue;
            otherTotal += col.Width.IsAbsolute ? col.Width.Value : BaseColumnWidths[i];
        }

        var nimiCol = OhjelmaGrid.Columns[6];
        var toimitusCol = OhjelmaGrid.Columns[9];
        double nimiCurrent = nimiCol.IsVisible ? (nimiCol.Width.IsAbsolute ? nimiCol.Width.Value : BaseColumnWidths[6]) : 0;
        double toimitusCurrent = toimitusCol.IsVisible ? (toimitusCol.Width.IsAbsolute ? toimitusCol.Width.Value : BaseColumnWidths[9]) : 0;

        double currentTotal = otherTotal + nimiCurrent + toimitusCurrent;
        double deficit = targetTotal - currentTotal;
        if (Math.Abs(deficit) <= 1.0) return;

        double scale = Math.Max(0.85, _lastScaleFontSize / 13.0);
        double minNimi = nimiCol.IsVisible ? Math.Round(140 * scale) : 0;
        double minToimitus = toimitusCol.IsVisible ? Math.Round(90 * scale) : 0;
        double availableForFlex = targetTotal - otherTotal;

        if (nimiCol.IsVisible && toimitusCol.IsVisible)
        {
            double nimiNew;
            double toimitusNew;

            if (availableForFlex <= minNimi + minToimitus)
            {
                nimiNew = minNimi;
                toimitusNew = minToimitus;
            }
            else
            {
                nimiNew = Math.Max(minNimi, nimiCurrent + deficit * 0.65);
                toimitusNew = Math.Max(minToimitus, toimitusCurrent + deficit * 0.35);

                double overflow = (nimiNew + toimitusNew) - availableForFlex;
                if (deficit < 0 && overflow > 0.5)
                {
                    if (nimiNew > minNimi)
                        nimiNew = Math.Max(minNimi, nimiNew - overflow);
                    if ((nimiNew + toimitusNew) - availableForFlex > 0.5 && toimitusNew > minToimitus)
                        toimitusNew = Math.Max(minToimitus, toimitusNew - ((nimiNew + toimitusNew) - availableForFlex));
                }

                nimiNew = Math.Round(nimiNew);
                toimitusNew = Math.Max(minToimitus, Math.Round(availableForFlex - nimiNew));
            }

            if (Math.Abs(nimiNew - nimiCurrent) >= 0.5)
                nimiCol.Width = new DataGridLength(nimiNew, DataGridLengthUnitType.Pixel);
            if (Math.Abs(toimitusNew - toimitusCurrent) >= 0.5)
                toimitusCol.Width = new DataGridLength(toimitusNew, DataGridLengthUnitType.Pixel);
        }
        else if (nimiCol.IsVisible)
        {
            double nimiNew = Math.Max(minNimi, Math.Round(availableForFlex));
            if (Math.Abs(nimiNew - nimiCurrent) >= 0.5)
                nimiCol.Width = new DataGridLength(nimiNew, DataGridLengthUnitType.Pixel);
        }
        else if (toimitusCol.IsVisible)
        {
            double toimitusNew = Math.Max(minToimitus, Math.Round(availableForFlex));
            if (Math.Abs(toimitusNew - toimitusCurrent) >= 0.5)
                toimitusCol.Width = new DataGridLength(toimitusNew, DataGridLengthUnitType.Pixel);
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        var asetukset = SovellusAsetukset.Instance;
        if (WindowState == WindowState.Maximized)
        {
            asetukset.IkkunaTila = 1;
        }
        else
        {
            asetukset.IkkunaTila = 0;
            if (Bounds.Width >= 400 && Bounds.Height >= 300)
            {
                asetukset.IkkunaLeveys = Math.Round(Bounds.Width);
                asetukset.IkkunaKorkeus = Math.Round(Bounds.Height);
            }
        }

        asetukset.Tallenna();

        if (DataContext is MainWindowViewModel vm)
        {
            vm.TallennaIstunto();
        }
    }


    // VÄLILEHTIEN RAAHAUS
    private void TabCloseButton_Click(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { CommandParameter: Valilehti tab } && DataContext is MainWindowViewModel vm)
        {
            vm.SuljeValilehti(tab);
        }
    }

    private void Tab_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        Visual? src = e.Source as Visual;
        while (src != null && src != sender)
        {
            if (src is Button)
            {
                e.Handled = true;
                return;
            }
            src = src.GetVisualParent();
        }

        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            if (sender is Control c && c.DataContext is Valilehti tab)
            {
                _draggedTab = tab;
                _dragStartPos = e.GetPosition(this);
                _isDraggingTab = false;
            }
        }
    }

    private void Tab_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (_draggedTab == null) return;

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _draggedTab = null;
            _isDraggingTab = false;
            return;
        }

        var currentPos = e.GetPosition(this);
        if (!_isDraggingTab)
        {
            if (Math.Abs(currentPos.X - _dragStartPos.X) > 10)
            {
                _isDraggingTab = true;
            }
        }

        if (_isDraggingTab)
        {
            var hit = this.InputHitTest(currentPos) as Visual;
            Valilehti? targetTab = null;

            Visual? curr = hit;
            while (curr != null)
            {
                if (curr is Control { DataContext: Valilehti v } && v != _draggedTab)
                {
                    targetTab = v;
                    break;
                }
                curr = curr.GetVisualParent();
            }

            if (targetTab != null)
            {
                if (DataContext is MainWindowViewModel vm)
                {
                    int oldIdx = vm.Valilehdet.IndexOf(_draggedTab);
                    int newIdx = vm.Valilehdet.IndexOf(targetTab);

                    if (oldIdx >= 0 && newIdx >= 0 && oldIdx != newIdx)
                    {
                        vm.Valilehdet.Move(oldIdx, newIdx);
                        vm.PaivitaValilehtienNumerot();
                        _dragStartPos = currentPos;
                    }
                }
            }
        }
    }

    private void Tab_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _draggedTab = null;
        _isDraggingTab = false;
    }
    
    // DATAGRID JA APUTOIMINNOT
    private void AsetaOletusSarakeJosTarpeen()
    {
        if (OhjelmaGrid == null || OhjelmaGrid.Columns.Count == 0) return;
        if (OhjelmaGrid.SelectedIndex < 0 || OhjelmaGrid.SelectedItem == null) return;
        if (OhjelmaGrid.CurrentColumn != null) return;

        try
        {
            var nimiCol = (OhjelmaGrid.Columns.Count > 6 && OhjelmaGrid.Columns[6].IsVisible)
                ? OhjelmaGrid.Columns[6]
                : (OhjelmaGrid.Columns.FirstOrDefault(c => c.IsVisible) ?? OhjelmaGrid.Columns[0]);
            OhjelmaGrid.CurrentColumn = nimiCol;
        }
        catch (InvalidOperationException)
        {
            // DataGrid ei ole vielä kiinnittänyt aktiivista riviä (CurrentSlot == -1)
        }
    }

    private void OhjelmaGrid_LoadingRow(object? sender, DataGridRowEventArgs e)
    {
        if (e.Row.DataContext is TvlrRow r && r.OnkoKorostettu)
        {
            if (!e.Row.Classes.Contains("highlighted-row"))
                e.Row.Classes.Add("highlighted-row");
        }
        else
        {
            e.Row.Classes.Remove("highlighted-row");
        }
    }

    private void OhjelmaGrid_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is DataGrid grid)
        {
            var rowVisual = (e.Source as Visual) as DataGridRow ?? (e.Source as Visual)?.FindAncestorOfType<DataGridRow>();
            var row = (rowVisual?.DataContext as TvlrRow) ?? (grid.SelectedItem as TvlrRow);

            if (row != null)
            {
                int colIndex = -1;
                if (rowVisual != null)
                {
                    var pos = e.GetPosition(rowVisual);
                    colIndex = GetHitColumnIndex(rowVisual, pos);
                }

                if (colIndex < 0 && grid.CurrentColumn != null)
                {
                    colIndex = grid.Columns.IndexOf(grid.CurrentColumn);
                }
                
                if (colIndex >= 0 && colIndex <= 4 && DataContext is MainWindowViewModel vm)
                {
                    vm.AsetaKanavaJaPaiva(row.VerkkoNimi, row.Paiva.Date, row.DOCN);
                }
                else
                {
                    AvaaKuvaus(row);
                }
            }
        }
    }

    private void OhjelmaGrid_Sorting(object? sender, DataGridColumnEventArgs e)
    {
        e.Handled = true; // Estetään Avalonian oletuslajittelu
        if (DataContext is MainWindowViewModel vm)
        {
            int colIndex = OhjelmaGrid.Columns.IndexOf(e.Column);
            if (colIndex >= 0 && colIndex < ColumnSortKeys.Length)
            {
                vm.LajitteleSarakkeenMukaan(ColumnSortKeys[colIndex]);
            }
        }
    }

    private void TxtHaku_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down || e.Key == Key.Enter)
        {
            e.Handled = true;
            if (DataContext is MainWindowViewModel vm)
            {
                vm.VarmistaHakuValmis();
            }
            SiirraFokusOhjelmalistaan();
        }
    }

    internal void SiirraFokusOhjelmalistaan() => VarmistaRiviValittuJaFokusoi(scrollIntoView: true);

    private void PalautaFokusOhjelmalistaan() => VarmistaRiviValittuJaFokusoi(scrollIntoView: false);

    private void VarmistaRiviValittuJaFokusoi(bool scrollIntoView)
    {
        if (DataContext is MainWindowViewModel vm && vm.NaytettavatOhjelmat.Count > 0)
        {
            if (OhjelmaGrid.SelectedItem == null || OhjelmaGrid.SelectedIndex < 0)
            {
                OhjelmaGrid.SelectedIndex = 0;
            }

            AsetaOletusSarakeJosTarpeen();

            if (scrollIntoView && OhjelmaGrid.SelectedItem != null)
            {
                OhjelmaGrid.ScrollIntoView(OhjelmaGrid.SelectedItem, OhjelmaGrid.Columns[0]);
            }
        }

        OhjelmaGrid.Focus();
    }

    private void PalautaFokusHakukenttaan()
    {
        txtHaku.Focus();
        int len = txtHaku.Text?.Length ?? 0;
        txtHaku.SelectionStart = len;
        txtHaku.SelectionEnd = len;
        txtHaku.CaretIndex = len;
    }

    private void OhjelmaGrid_PreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (YritaKasitellaSarakeOtsikkoNappain(e))
        {
            return;
        }

        if (!e.KeyModifiers.HasFlag(KeyModifiers.Alt) &&
            e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End)
        {
            _pendingNavHorizontalOffset = GetGridHorizontalOffset();
        }
    }

    private void OhjelmaGrid_PostKeyDown(object? sender, KeyEventArgs e)
    {
        if (_pendingNavHorizontalOffset is double prevOffset)
        {
            _pendingNavHorizontalOffset = null;
            KorjaaVaakaVieritysNavigoinninJalkeen(prevOffset);
        }
    }

    private async void OhjelmaGrid_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (_isAutoScrolling)
            {
                StopAutoScroll();
            }
            else
            {
                PalautaFokusHakukenttaan();
            }
            return;
        }

        // Ctrl+C
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.C)
        {
            if (sender is DataGrid grid && grid.SelectedItem is TvlrRow row)
            {
                int colIndex = grid.CurrentColumn != null ? grid.Columns.IndexOf(grid.CurrentColumn) : -1;
                string textToCopy = GetCellTextByColumnIndex(row, colIndex);
                if (string.IsNullOrEmpty(textToCopy))
                    textToCopy = row.Nimi;

                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                if (clipboard != null)
                {
                    await clipboard.SetTextAsync(textToCopy);
                    if (DataContext is MainWindowViewModel vm)
                    {
                        vm.StatusTeksti = $"Kopioitu leikepöydälle: {textToCopy}";
                    }
                }
                e.Handled = true;
            }
            return;
        }

        if (e.Key == Key.Space || e.Key == Key.Enter)
        {
            var row = (OhjelmaGrid.SelectedItem as TvlrRow)
                      ?? ((DataContext as MainWindowViewModel)?.ValittuOhjelma);
            if (row != null)
            {
                AvaaKuvaus(row);
                e.Handled = true;
            }
            return;
        }
        
        if ((e.Key >= Key.D0 && e.Key <= Key.D9) || (e.Key >= Key.NumPad0 && e.Key <= Key.NumPad9) || e.Key == Key.OemPeriod || e.Key == Key.Decimal)
        {
            char merkki;
            if (e.Key == Key.OemPeriod || e.Key == Key.Decimal) merkki = '.';
            else if (e.Key >= Key.D0 && e.Key <= Key.D9) merkki = (char)('0' + (e.Key - Key.D0));
            else merkki = (char)('0' + (e.Key - Key.NumPad0));

            _pvmTimer.Stop();
            _pvmTimer.Start();
            _pvmPuskuri += merkki;

            if (DateTime.TryParseExact(_pvmPuskuri, "d.M.yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime pvm))
            {
                if (DataContext is MainWindowViewModel vm)
                {
                    vm.HaeValilla = false;
                    vm.HaePaivalla = true;
                    vm.TarkkaPaiva = pvm;
                    _pvmPuskuri = "";
                    _pvmTimer.Stop();
                }
            }

            e.Handled = true;
        }
    }

    private void AvaaKuvaus(TvlrRow row)
    {
        string kuvaus = string.IsNullOrWhiteSpace(row.TIETOJA)
            ? "Tälle ohjelmalle ei ole kuvausta."
            : row.TIETOJA.Trim();

        ShowDescriptionPopup(row.Nimi, kuvaus);
    }

    private Window? _currentDescriptionPopup;

    private void ShowDescriptionPopup(string title, string body)
    {
        if (_currentDescriptionPopup != null)
        {
            try { _currentDescriptionPopup.Close(); } catch { }
            _currentDescriptionPopup = null;
        }

        var popup = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            MinWidth = 320,
            MaxWidth = 640,
            MinHeight = 80,
            MaxHeight = 650,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Topmost = SovellusAsetukset.Instance.AinaPaalla,
            FontFamily = SovellusAsetukset.Instance.KayttoliittymaFontti,
            Foreground = SovellusAsetukset.Instance.TekstiVari,
            Background = SovellusAsetukset.Instance.IkkunanTausta,
            ShowInTaskbar = false,
            CanResize = true
        };

        _currentDescriptionPopup = popup;

        var txt = new TextBox
        {
            Text = body,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Foreground = SovellusAsetukset.Instance.TekstiVari,
            Margin = new Thickness(12),
            MaxWidth = 600,
            FontSize = 14
        };

        var scroller = new ScrollViewer
        {
            Content = txt,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };

        popup.Content = scroller;

        bool closingByEscape = false;
        bool isClosing = false;

        popup.AddHandler(InputElement.KeyDownEvent, (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                closingByEscape = true;
                if (!isClosing)
                {
                    isClosing = true;
                    // Aktivoidaan pääikkuna ensin (isClosing=true estää Deactivated-tuplakutsun),
                    // jotta Windows ei siirrä Z-järjestystä toisen sovelluksen ikkunaan popupin sulkeutuessa.
                    this.Activate();
                    popup.Close();
                }
            }
        }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);

        popup.Deactivated += (s, e) =>
        {
            if (!isClosing)
            {
                isClosing = true;
                Dispatcher.UIThread.Post(() => popup.Close(), DispatcherPriority.Background);
            }
        };

        popup.Closed += (s, e) =>
        {
            isClosing = true;
            if (_currentDescriptionPopup == popup)
            {
                _currentDescriptionPopup = null;
            }

            if (closingByEscape)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (!this.IsActive) this.Activate();
                    PalautaFokusOhjelmalistaan();
                }, DispatcherPriority.Input);
            }
            else if (this.IsActive && !txtHaku.IsFocused)
            {
                Dispatcher.UIThread.Post(PalautaFokusOhjelmalistaan, DispatcherPriority.Input);
            }
        };

        popup.Show(this);
    }

    private async void Asetukset_Click(object? sender, RoutedEventArgs e)
    {
        var asetukset = new AsetuksetWindow();
        await asetukset.ShowDialog(this);
        this.Activate();
        Dispatcher.UIThread.Post(PalautaFokusOhjelmalistaan, DispatcherPriority.Input);
    }

    private void TyhjennaHaku_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            vm.Haku = "";
            txtHaku.Focus();
        }
    }

    private void SuljeLisaSuodattimet_Click(object? sender, RoutedEventArgs e)
    {
        btnLisaSuodattimet.Flyout?.Hide();
        PalautaFokusOhjelmalistaan();
    }

    private async void TarkistaPaivitykset_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            await vm.TarkistaPaivityksetAsync(
                vahvistaKysely: (viesti, otsikko) => ShowMessageBoxAsync(otsikko, viesti, isYesNo: true),
                naytaViesti: (viesti, otsikko) => _ = ShowMessageBoxAsync(otsikko, viesti, isYesNo: false),
                manuaalinen: true
            );
        }
    }

    private async Task<bool> ShowMessageBoxAsync(string title, string message, bool isYesNo = false)
    {
        var tcs = new TaskCompletionSource<bool>();

        var dialog = new Window
        {
            Title = title,
            Width = 460,
            Height = 280,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Topmost = SovellusAsetukset.Instance.AinaPaalla,
            FontFamily = SovellusAsetukset.Instance.KayttoliittymaFontti,
            Foreground = SovellusAsetukset.Instance.TekstiVari,
            Background = SovellusAsetukset.Instance.IkkunanTausta
        };

        var panel = new StackPanel { Margin = new Thickness(18), Spacing = 16 };
        var scroll = new ScrollViewer
        {
            MaxHeight = 160,
            Content = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                Foreground = SovellusAsetukset.Instance.TekstiVari,
                FontSize = 13
            }
        };
        panel.Children.Add(scroll);

        var btnPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Margin = new Thickness(0, 10, 0, 0)
        };

        if (isYesNo)
        {
            var btnYes = new Button { Content = "Kyllä", Width = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
            var btnNo = new Button { Content = "Ei", Width = 80, HorizontalContentAlignment = HorizontalAlignment.Center };

            btnYes.Click += (_, __) => { tcs.TrySetResult(true); dialog.Close(); };
            btnNo.Click += (_, __) => { tcs.TrySetResult(false); dialog.Close(); };

            btnPanel.Children.Add(btnYes);
            btnPanel.Children.Add(btnNo);
        }
        else
        {
            var btnOk = new Button { Content = "OK", Width = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
            btnOk.Click += (_, __) => { tcs.TrySetResult(true); dialog.Close(); };
            btnPanel.Children.Add(btnOk);
        }

        panel.Children.Add(btnPanel);
        dialog.Content = panel;

        dialog.Closed += (_, __) => tcs.TrySetResult(false);
        await dialog.ShowDialog(this);

        return await tcs.Task;
    }

    private async Task ShowHighlightDialogAsync()
    {
        if (DataContext is not MainWindowViewModel vm) return;

        var dialog = new Window
        {
            Title = "Etsi näkyvistä ohjelmista",
            Width = 420,
            Height = 170,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Topmost = SovellusAsetukset.Instance.AinaPaalla,
            FontFamily = SovellusAsetukset.Instance.KayttoliittymaFontti,
            Foreground = SovellusAsetukset.Instance.TekstiVari,
            Background = SovellusAsetukset.Instance.IkkunanTausta
        };

        var panel = new StackPanel { Margin = new Thickness(16), Spacing = 12 };
        panel.Children.Add(new TextBlock { Text = "Korostettava teksti:", FontSize = 13 });

        var input = new TextBox { Text = vm.KorostusHaku };
        panel.Children.Add(input);

        var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
        var btnOk = new Button { Content = "Korosta", Width = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
        var btnCancel = new Button { Content = "Peruuta", Width = 80, HorizontalContentAlignment = HorizontalAlignment.Center };

        btnOk.Click += (_, __) =>
        {
            vm.AsetaKorostusHaku(input.Text ?? "");
            dialog.Close();
        };

        btnCancel.Click += (_, __) => dialog.Close();

        input.KeyDown += (_, ke) =>
        {
            if (ke.Key == Key.Enter)
            {
                ke.Handled = true;
                vm.AsetaKorostusHaku(input.Text ?? "");
                dialog.Close();
            }
            else if (ke.Key == Key.Escape)
            {
                ke.Handled = true;
                dialog.Close();
            }
        };

        btnPanel.Children.Add(btnOk);
        btnPanel.Children.Add(btnCancel);
        panel.Children.Add(btnPanel);
        dialog.Content = panel;

        await dialog.ShowDialog(this);
    }
    
    private void AlustaKalenteri(CalendarDatePicker? dtp)
    {
        if (dtp == null) return;

        dtp.CalendarOpened += (_, _) =>
        {
            if (CalendarDatePickerCalendarField?.GetValue(dtp) is InputElement cal && _kanavatKeyHosts.Add(cal))
            {
                cal.AddHandler(InputElement.KeyDownEvent, (_, ke) =>
                {
                    if (ke.Key is Key.Enter or Key.Escape)
                    {
                        _kalenteriSuljettuNappaimistolla = dtp;
                        _lastCalendarClosedTick = Environment.TickCount64;
                    }
                }, RoutingStrategies.Tunnel, handledEventsToo: true);
            }

            if (CalendarDatePickerPopupField?.GetValue(dtp) is Popup pop &&
                pop.Child is Visual popVis &&
                TopLevel.GetTopLevel(popVis) is InputElement popTop &&
                _kanavatKeyHosts.Add(popTop))
            {
                popTop.AddHandler(InputElement.KeyDownEvent, (_, ke) =>
                {
                    if (ke.Key is Key.Enter or Key.Escape)
                    {
                        _kalenteriSuljettuNappaimistolla = dtp;
                        _lastCalendarClosedTick = Environment.TickCount64;
                    }
                }, RoutingStrategies.Tunnel, handledEventsToo: true);
            }
        };

        dtp.CalendarClosed += (_, _) =>
        {
            _lastCalendarClosedTick = Environment.TickCount64;
            bool wasKeyboard = ReferenceEquals(_kalenteriSuljettuNappaimistolla, dtp);

            Dispatcher.UIThread.Post(() =>
            {
                if (wasKeyboard || PitaakoPalauttaaKalenterifokus(dtp))
                {
                    PalautaFokusKalenterikenttaan(dtp, forceRefocus: true);
                }
            }, DispatcherPriority.Input);

            Dispatcher.UIThread.Post(() =>
            {
                if (!dtp.IsDropDownOpen && dtp.IsEffectivelyVisible && dtp.IsEnabled &&
                    (wasKeyboard || PitaakoPalauttaaKalenterifokus(dtp)))
                {
                    PalautaFokusKalenterikenttaan(dtp, forceRefocus: false);
                }
                if (ReferenceEquals(_kalenteriSuljettuNappaimistolla, dtp))
                {
                    _kalenteriSuljettuNappaimistolla = null;
                }
            }, DispatcherPriority.Background);
        };
    }

    private static TextBox? HaeKalenterinTekstikentta(CalendarDatePicker dtp)
    {
        return (CalendarDatePickerTextBoxField?.GetValue(dtp) as TextBox)
            ?? dtp.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
    }

    private static bool PitaakoPalauttaaKalenterifokus(CalendarDatePicker dtp)
    {
        var fm = TopLevel.GetTopLevel(dtp)?.FocusManager;
        var focused = fm?.GetFocusedElement();
        if (focused == null) return true;
        if (ReferenceEquals(focused, dtp)) return true;
        if (focused is Visual vis)
        {
            return ReferenceEquals(vis.FindAncestorOfType<CalendarDatePicker>(), dtp);
        }
        return false;
    }

    private void PalautaFokusKalenterikenttaan(CalendarDatePicker dtp, bool forceRefocus = true)
    {
        if (!dtp.IsEffectivelyVisible || !dtp.IsEnabled) return;

        var topLevel = TopLevel.GetTopLevel(dtp);
        if (topLevel is Window w && !w.IsActive)
        {
            w.Activate();
        }

        var tb = HaeKalenterinTekstikentta(dtp);
        var fm = topLevel?.FocusManager;

        if (tb != null && tb.IsEffectivelyVisible && tb.IsEnabled)
        {
            if (forceRefocus && fm != null && ReferenceEquals(fm.GetFocusedElement(), tb))
            {
                var btn = dtp.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Focusable);
                if (btn != null)
                {
                    fm.Focus(btn, NavigationMethod.Pointer);
                }
                else
                {
                    var altTarget = dtp.GetVisualDescendants()
                        .OfType<InputElement>()
                        .FirstOrDefault(x => x.Focusable && !ReferenceEquals(x, tb));
                    if (altTarget != null)
                    {
                        fm.Focus(altTarget, NavigationMethod.Pointer);
                    }
                }
            }

            if (fm != null)
                fm.Focus(tb, NavigationMethod.Tab);
            else
                tb.Focus(NavigationMethod.Tab);

            tb.CaretIndex = tb.Text?.Length ?? 0;
        }
        else
        {
            if (fm != null)
                fm.Focus(dtp, NavigationMethod.Tab);
            else
                dtp.Focus(NavigationMethod.Tab);
        }
    }

    private void FokusoiVuosi()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!nudVuosi.IsEffectivelyVisible || !nudVuosi.IsEnabled) return;
            var tb = nudVuosi.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
            if (tb != null && tb.IsEffectivelyVisible && tb.IsEnabled)
            {
                tb.Focus(NavigationMethod.Tab);
                tb.SelectAll();
            }
            else
            {
                nudVuosi.Focus(NavigationMethod.Tab);
            }
        }, DispatcherPriority.Input);
    }

    private void FokusoiValiKentta(MainWindowViewModel vm, CalendarDatePicker widePicker, CalendarDatePicker flyoutPicker)
    {
        if (vm.OnkoKompaktiTila)
        {
            AvaaLisaSuodattimetJaFokusoi(() => PalautaFokusKalenterikenttaan(flyoutPicker, forceRefocus: false));
        }
        else
        {
            Dispatcher.UIThread.Post(() => PalautaFokusKalenterikenttaan(widePicker, forceRefocus: false), DispatcherPriority.Input);
        }
    }

    private void FokusoiViikonpaiva(MainWindowViewModel vm)
    {
        if (vm.OnkoKompaktiTila)
        {
            AvaaLisaSuodattimetJaFokusoi(() => cmbViikonpaivaFlyout.Focus(NavigationMethod.Tab));
        }
        else
        {
            Dispatcher.UIThread.Post(() => cmbViikonpaiva.Focus(NavigationMethod.Tab), DispatcherPriority.Input);
        }
    }

    private void FokusoiKellonaika(MainWindowViewModel vm)
    {
        void FokusoiTxt(TextBox tb)
        {
            if (!tb.IsEffectivelyVisible || !tb.IsEnabled) return;
            tb.Focus(NavigationMethod.Tab);
            tb.SelectAll();
        }

        if (vm.OnkoKompaktiTila)
        {
            AvaaLisaSuodattimetJaFokusoi(() => FokusoiTxt(txtKelloAlkuFlyout));
        }
        else
        {
            Dispatcher.UIThread.Post(() => FokusoiTxt(txtKelloAlku), DispatcherPriority.Input);
        }
    }

    private void AvaaLisaSuodattimetJaFokusoi(Action onReady)
    {
        if (btnLisaSuodattimet.Flyout?.IsOpen != true)
        {
            _skipNextFlyoutAutoFocus = true;
            btnLisaSuodattimet.Flyout?.ShowAt(btnLisaSuodattimet);
            Dispatcher.UIThread.Post(onReady, DispatcherPriority.Loaded);
        }
        else
        {
            Dispatcher.UIThread.Post(onReady, DispatcherPriority.Input);
        }
    }

    private static DataGridColumn? HaeOtsikonSarake(DataGridColumnHeader header)
    {
        return DataGridHeaderOwningColumnDelegate?.Invoke(header);
    }

    private List<DataGridColumnHeader> HaeNakyvatSarakeOtsikot()
    {
        if (OhjelmaGrid == null) return new List<DataGridColumnHeader>(0);
        return OhjelmaGrid.GetVisualDescendants()
            .OfType<DataGridColumnHeader>()
            .Select(h => (Header: h, Col: HaeOtsikonSarake(h)))
            .Where(x => x.Col != null && x.Col.IsVisible && OhjelmaGrid.Columns.Contains(x.Col))
            .OrderBy(x => x.Col!.DisplayIndex)
            .Select(x => x.Header)
            .ToList();
    }

    private DataGridColumnHeader? HaeFokusoituSarakeOtsikko()
    {
        var focused = FocusManager?.GetFocusedElement() as Visual;
        if (focused == null) return null;
        return focused as DataGridColumnHeader ?? focused.FindAncestorOfType<DataGridColumnHeader>();
    }

    private bool OnkoSarakeOtsikkoFokusoitu() => HaeFokusoituSarakeOtsikko() != null;

    private void VarmistaSarakeVaakasuunnassaNakyvissa(DataGridColumn col, bool allowRightScroll)
    {
        if (OhjelmaGrid == null || !TryGetColumnHorizontalBounds(col, out double colLeft, out double colRight))
            return;

        _gridVerticalScrollBar ??= OhjelmaGrid.GetVisualDescendants()
            .OfType<ScrollBar>()
            .FirstOrDefault(sb => sb.Name == "PART_VerticalScrollbar" || sb.Orientation == Orientation.Vertical);
        double vScrollWidth = (_gridVerticalScrollBar != null && _gridVerticalScrollBar.IsVisible && _gridVerticalScrollBar.Bounds.Width > 0)
            ? _gridVerticalScrollBar.Bounds.Width
            : 18.0;
        double viewportWidth = OhjelmaGrid.Bounds.Width - vScrollWidth - 2.0;
        if (viewportWidth <= 80.0) return;

        double offset = GetGridHorizontalOffset();
        if (colLeft < offset)
        {
            SetGridHorizontalOffset(colLeft);
        }
        else if (colRight > offset + viewportWidth)
        {
            double colWidth = colRight - colLeft;
            if (allowRightScroll)
            {
                double target = Math.Min(colLeft, colRight - viewportWidth);
                if (target > offset) SetGridHorizontalOffset(target);
            }
            else if (colLeft + Math.Min(colWidth, 80.0) > offset + viewportWidth)
            {
                SetGridHorizontalOffset(colLeft);
            }
        }
    }

    private void FokusoiSarakeOtsikko(DataGridColumnHeader header, bool fullRightScroll)
    {
        header.Focusable = true;
        var owningCol = HaeOtsikonSarake(header);
        _focusedHeaderColumn = owningCol;
        if (owningCol != null)
        {
            VarmistaSarakeVaakasuunnassaNakyvissa(owningCol, fullRightScroll);
        }
        FocusManager?.Focus(header, NavigationMethod.Directional);
        if (!header.IsFocused)
        {
            header.Focus(NavigationMethod.Directional);
        }
    }

    private void SiirraFokusSarakeOtsikoihin()
    {
        if (btnKanavat.Flyout?.IsOpen == true) btnKanavat.Flyout.Hide();
        if (btnLisaSuodattimet.Flyout?.IsOpen == true) btnLisaSuodattimet.Flyout.Hide();
        cmbToimitus.IsDropDownOpen = false;
        cmbToimitusFlyout.IsDropDownOpen = false;

        var headers = HaeNakyvatSarakeOtsikot();
        if (headers.Count == 0) return;

        var targetCol = OhjelmaGrid.CurrentColumn
                        ?? _focusedHeaderColumn
                        ?? (OhjelmaGrid.Columns.Count > 1 && OhjelmaGrid.Columns[1].IsVisible ? OhjelmaGrid.Columns[1] : null);

        var targetHeader = (targetCol != null
            ? headers.FirstOrDefault(h => ReferenceEquals(HaeOtsikonSarake(h), targetCol))
            : null) ?? headers[0];

        FokusoiSarakeOtsikko(targetHeader, fullRightScroll: false);
    }

    private bool YritaKasitellaSarakeOtsikkoNappain(KeyEventArgs e)
    {
        var activeHeader = HaeFokusoituSarakeOtsikko();
        if (activeHeader == null && e.Source is Visual src)
        {
            activeHeader = src as DataGridColumnHeader ?? src.FindAncestorOfType<DataGridColumnHeader>();
        }
        if (activeHeader == null) return false;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt) || e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return false;
        }

        if (e.Key is Key.Escape or Key.Down)
        {
            e.Handled = true;
            _focusedHeaderColumn = null;
            _sortFromHeaderColumn = null;
            PalautaFokusOhjelmalistaan();
            return true;
        }

        var headers = HaeNakyvatSarakeOtsikot();
        if (headers.Count == 0) return false;

        int idx = headers.IndexOf(activeHeader);
        if (idx < 0 && HaeOtsikonSarake(activeHeader) is DataGridColumn activeCol)
        {
            idx = headers.FindIndex(h => ReferenceEquals(HaeOtsikonSarake(h), activeCol));
        }
        if (idx < 0) idx = 0;

        if (e.Key == Key.Left)
        {
            e.Handled = true;
            if (idx > 0) FokusoiSarakeOtsikko(headers[idx - 1], fullRightScroll: true);
            return true;
        }

        if (e.Key == Key.Right)
        {
            e.Handled = true;
            if (idx + 1 < headers.Count) FokusoiSarakeOtsikko(headers[idx + 1], fullRightScroll: true);
            return true;
        }

        if (e.Key == Key.Home)
        {
            e.Handled = true;
            FokusoiSarakeOtsikko(headers[0], fullRightScroll: true);
            return true;
        }

        if (e.Key == Key.End)
        {
            e.Handled = true;
            FokusoiSarakeOtsikko(headers[^1], fullRightScroll: true);
            return true;
        }

        if (e.Key is Key.Enter or Key.Space)
        {
            e.Handled = true;
            if (HaeOtsikonSarake(activeHeader) is DataGridColumn col && DataContext is MainWindowViewModel vm)
            {
                int colIndex = OhjelmaGrid.Columns.IndexOf(col);
                if (colIndex >= 0 && colIndex < ColumnSortKeys.Length)
                {
                    _sortFromHeaderColumn = col;
                    _focusedHeaderColumn = col;
                    vm.LajitteleSarakkeenMukaan(ColumnSortKeys[colIndex]);
                }
            }
            return true;
        }

        if (e.Key is Key.Up or Key.PageUp or Key.PageDown)
        {
            e.Handled = true;
            return true;
        }

        return false;
    }

    private void KanavatFlyout_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled) return;

        if (((e.KeyModifiers.HasFlag(KeyModifiers.Alt) || e.KeyModifiers.HasFlag(KeyModifiers.Control)) && e.Key == Key.K) || e.Key == Key.Escape)
        {
            e.Handled = true;
            btnKanavat.Flyout?.Hide();
            SiirraFokusOhjelmalistaan();
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            btnKanavat.Flyout?.Hide();
            SiirraFokusOhjelmalistaan();
            return;
        }

        var container = (btnKanavat.Flyout as Flyout)?.Content as Visual ?? (sender as Visual);
        var checkBoxes = container?.GetVisualDescendants().OfType<CheckBox>().ToList();
        if (checkBoxes != null && checkBoxes.Count > 0)
        {
            CheckBox? FindFocusedCheckBox() =>
                checkBoxes.FirstOrDefault(c => c.IsFocused || c.IsKeyboardFocusWithin);

            void FocusCheckBox(CheckBox target)
            {
                TopLevel.GetTopLevel(target)?.FocusManager?.Focus(target, NavigationMethod.Directional);
                if (!target.IsFocused)
                {
                    target.Focus(NavigationMethod.Directional);
                }
                target.BringIntoView();
            }

            if (e.Key == Key.Down)
            {
                e.Handled = true;
                var current = FindFocusedCheckBox();
                int idx = current != null ? checkBoxes.IndexOf(current) : -1;
                int next = Math.Min(checkBoxes.Count - 1, idx + 1);
                FocusCheckBox(checkBoxes[next]);
                return;
            }

            if (e.Key == Key.Up)
            {
                e.Handled = true;
                var current = FindFocusedCheckBox();
                int idx = current != null ? checkBoxes.IndexOf(current) : checkBoxes.Count;
                int prev = Math.Max(0, idx - 1);
                FocusCheckBox(checkBoxes[prev]);
                return;
            }

            if (e.Key == Key.Home)
            {
                e.Handled = true;
                FocusCheckBox(checkBoxes[0]);
                return;
            }

            if (e.Key == Key.End)
            {
                e.Handled = true;
                FocusCheckBox(checkBoxes[^1]);
                return;
            }

            if (e.Key == Key.Space)
            {
                e.Handled = true;
                var current = FindFocusedCheckBox();
                if (current == null)
                {
                    current = checkBoxes[0];
                    FocusCheckBox(current);
                }
                current.IsChecked = !(current.IsChecked == true);
                return;
            }
        }
    }

    private void CmbToimitus_KeyDown(object? sender, KeyEventArgs e)
    {
        var targetCmb = sender as ComboBox ?? cmbToimitus;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt) && !e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.T)
        {
            e.Handled = true;
            targetCmb.IsDropDownOpen = !targetCmb.IsDropDownOpen;
            if (!targetCmb.IsDropDownOpen)
            {
                SiirraFokusOhjelmalistaan();
            }
            return;
        }

        if (e.Key == Key.Down)
        {
            e.Handled = true;
            if (DataContext is MainWindowViewModel vm && vm.Toimitukset.Count > 0)
            {
                int next = targetCmb.SelectedIndex + 1;
                if (next < vm.Toimitukset.Count)
                {
                    targetCmb.SelectedIndex = next;
                }
            }
            return;
        }

        if (e.Key == Key.Up)
        {
            e.Handled = true;
            if (DataContext is MainWindowViewModel vm && vm.Toimitukset.Count > 0)
            {
                int prev = targetCmb.SelectedIndex - 1;
                if (prev >= 0)
                {
                    targetCmb.SelectedIndex = prev;
                }
            }
            return;
        }

        if (e.Key == Key.Space)
        {
            e.Handled = true;
            if (!targetCmb.IsDropDownOpen)
            {
                targetCmb.IsDropDownOpen = true;
            }
            else
            {
                targetCmb.IsDropDownOpen = false;
                SiirraFokusOhjelmalistaan();
            }
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            targetCmb.IsDropDownOpen = false;
            SiirraFokusOhjelmalistaan();
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            targetCmb.IsDropDownOpen = false;
            SiirraFokusOhjelmalistaan();
            return;
        }
    }

    private void MainWindow_PreviewKeyDown(object? sender, KeyEventArgs e)
    {
        // Shift+Alanuoli: Siirry AINA suoraan hakutuloksiin mistä tahansa
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.Down)
        {
            e.Handled = true;
            if (btnKanavat.Flyout?.IsOpen == true)
            {
                btnKanavat.Flyout.Hide();
            }
            if (btnLisaSuodattimet.Flyout?.IsOpen == true)
            {
                btnLisaSuodattimet.Flyout.Hide();
            }
            if (cmbToimitus.IsDropDownOpen)
            {
                cmbToimitus.IsDropDownOpen = false;
            }
            if (cmbToimitusFlyout.IsDropDownOpen)
            {
                cmbToimitusFlyout.IsDropDownOpen = false;
            }

            SiirraFokusOhjelmalistaan();
            return;
        }

        // F6: Siirry hakutulosten sarakeotsikoihin / palaa tuloksiin
        if (e.Key == Key.F6 && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            if (OnkoSarakeOtsikkoFokusoitu())
            {
                _focusedHeaderColumn = null;
                _sortFromHeaderColumn = null;
                PalautaFokusOhjelmalistaan();
            }
            else
            {
                SiirraFokusSarakeOtsikoihin();
            }
            return;
        }

        // Shift+F1: Pikanäppäinohje
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.F1)
        {
            e.Handled = true;
            PikanappaimetDialog.Nayta(this);
            return;
        }

        if (DataContext is not MainWindowViewModel vm) return;

        // Alt-pikanäppäimet (Alt ilman Ctrl/AltGr)
        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt) && !e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            // Alt+H: Haku
            if (e.Key == Key.H)
            {
                e.Handled = true;
                txtHaku.Focus();
                txtHaku.SelectAll();
                return;
            }

            // Alt+T: Toimitus (avaa tai sulkee)
            if (e.Key == Key.T)
            {
                e.Handled = true;
                if (vm.OnkoKompaktiTila)
                {
                    if (btnLisaSuodattimet.Flyout?.IsOpen != true)
                    {
                        AvaaLisaSuodattimetJaFokusoi(() =>
                        {
                            cmbToimitusFlyout.Focus();
                            cmbToimitusFlyout.IsDropDownOpen = true;
                        });
                    }
                    else
                    {
                        if (cmbToimitusFlyout.IsDropDownOpen)
                        {
                            cmbToimitusFlyout.IsDropDownOpen = false;
                            btnLisaSuodattimet.Flyout?.Hide();
                            SiirraFokusOhjelmalistaan();
                        }
                        else
                        {
                            cmbToimitusFlyout.Focus();
                            cmbToimitusFlyout.IsDropDownOpen = true;
                        }
                    }
                }
                else
                {
                    cmbToimitus.IsDropDownOpen = !cmbToimitus.IsDropDownOpen;
                    if (cmbToimitus.IsDropDownOpen)
                    {
                        cmbToimitus.Focus();
                        Dispatcher.UIThread.Post(() => cmbToimitus.Focus(), DispatcherPriority.Input);
                    }
                    else
                    {
                        SiirraFokusOhjelmalistaan();
                    }
                }
                return;
            }

            // Alt+K: Kanavat (avaa tai sulkee)
            if (e.Key == Key.K)
            {
                e.Handled = true;
                if (btnKanavat.Flyout?.IsOpen == true)
                {
                    btnKanavat.Flyout.Hide();
                    SiirraFokusOhjelmalistaan();
                }
                else
                {
                    btnKanavat.Flyout?.ShowAt(btnKanavat);
                }
                return;
            }

            // Alt+L: Lisäsuodattimet (avaa tai sulkee)
            if (e.Key == Key.L)
            {
                e.Handled = true;
                if (btnLisaSuodattimet.Flyout?.IsOpen == true)
                {
                    btnLisaSuodattimet.Flyout.Hide();
                    SiirraFokusOhjelmalistaan();
                }
                else
                {
                    btnLisaSuodattimet.Flyout?.ShowAt(btnLisaSuodattimet);
                }
                return;
            }

            // Alt+V: Hae päivämäärävälillä
            if (e.Key == Key.V)
            {
                e.Handled = true;
                vm.HaeValilla = !vm.HaeValilla;
                if (vm.HaeValilla)
                {
                    vm.HaePaivalla = false;
                    FokusoiValiKentta(vm, dtpAlku, dtpAlkuFlyout);
                }
                return;
            }

            // Alt+M: Alku pvm (ota käyttöön tarvittaessa & fokus)
            if (e.Key == Key.M)
            {
                e.Handled = true;
                if (!vm.HaeValilla)
                {
                    vm.HaePaivalla = false;
                    vm.HaeValilla = true;
                }
                FokusoiValiKentta(vm, dtpAlku, dtpAlkuFlyout);
                return;
            }

            // Alt+U: Loppu pvm (ota käyttöön tarvittaessa & fokus)
            if (e.Key == Key.U)
            {
                e.Handled = true;
                if (!vm.HaeValilla)
                {
                    vm.HaePaivalla = false;
                    vm.HaeValilla = true;
                }
                FokusoiValiKentta(vm, dtpLoppu, dtpLoppuFlyout);
                return;
            }

            // Alt+P: Hae päivämäärällä
            if (e.Key == Key.P)
            {
                e.Handled = true;
                vm.HaePaivalla = !vm.HaePaivalla;
                if (vm.HaePaivalla)
                {
                    vm.HaeValilla = false;
                    Dispatcher.UIThread.Post(() => PalautaFokusKalenterikenttaan(dtpPaiva, forceRefocus: false), DispatcherPriority.Input);
                }
                return;
            }

            // Alt+R: Päivämäärä (ota käyttöön tarvittaessa & fokus)
            if (e.Key == Key.R)
            {
                e.Handled = true;
                if (!vm.HaePaivalla)
                {
                    vm.HaeValilla = false;
                    vm.HaePaivalla = true;
                }
                Dispatcher.UIThread.Post(() => PalautaFokusKalenterikenttaan(dtpPaiva, forceRefocus: false), DispatcherPriority.Input);
                return;
            }

            // Alt+Y: Hae myös kuvauksesta
            if (e.Key == Key.Y)
            {
                e.Handled = true;
                vm.HaeKuvauksesta = !vm.HaeKuvauksesta;
                return;
            }

            // Alt+D: Hae vuodella
            if (e.Key == Key.D)
            {
                e.Handled = true;
                vm.HaeVuodella = !vm.HaeVuodella;
                if (vm.HaeVuodella)
                {
                    FokusoiVuosi();
                }
                return;
            }

            // Alt+O: Vuosi (ota käyttöön tarvittaessa & fokus)
            if (e.Key == Key.O)
            {
                e.Handled = true;
                if (!vm.HaeVuodella)
                {
                    vm.HaeVuodella = true;
                }
                FokusoiVuosi();
                return;
            }

            // Alt+I: Hae viikonpäivällä
            if (e.Key == Key.I)
            {
                e.Handled = true;
                vm.HaeViikonpaivalla = !vm.HaeViikonpaivalla;
                if (vm.HaeViikonpaivalla)
                {
                    FokusoiViikonpaiva(vm);
                }
                return;
            }

            // Alt+N: Viikonpäivä (ota käyttöön tarvittaessa & fokus)
            if (e.Key == Key.N)
            {
                e.Handled = true;
                if (!vm.HaeViikonpaivalla)
                {
                    vm.HaeViikonpaivalla = true;
                }
                FokusoiViikonpaiva(vm);
                return;
            }

            // Alt+J: Hae kellonajalla
            if (e.Key == Key.J)
            {
                e.Handled = true;
                vm.HaeKellonajalla = !vm.HaeKellonajalla;
                if (vm.HaeKellonajalla)
                {
                    FokusoiKellonaika(vm);
                }
                return;
            }

            // Alt+E: Kellonaika (ota käyttöön tarvittaessa & fokus)
            if (e.Key == Key.E)
            {
                e.Handled = true;
                if (!vm.HaeKellonajalla)
                {
                    vm.HaeKellonajalla = true;
                }
                FokusoiKellonaika(vm);
                return;
            }

            // Alt+S: Tyhjennä suodattimet
            if (e.Key == Key.S)
            {
                e.Handled = true;
                vm.TyhjennaCommand.Execute(null);
                return;
            }

            // Alt+A: Asetukset
            if (e.Key == Key.A)
            {
                e.Handled = true;
                Asetukset_Click(this, new RoutedEventArgs());
                return;
            }
        }
    }

    // PIKANÄPPÄIMET
    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Handled) return;

        if (e.Key == Key.Escape)
        {
            if (Environment.TickCount64 - _lastCalendarClosedTick < 150)
            {
                e.Handled = true;
                return;
            }
            if (_isAutoScrolling)
            {
                StopAutoScroll();
                e.Handled = true;
                return;
            }
            else if (!txtHaku.IsFocused)
            {
                e.Handled = true;
                PalautaFokusHakukenttaan();
                return;
            }
        }

        if (DataContext is MainWindowViewModel vm)
        {
            // Ctrl+Alt+F: Korostushaku
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.F)
            {
                e.Handled = true;
                await ShowHighlightDialogAsync();
                return;
            }

            // Ctrl+F: Hakukenttään
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.F)
            {
                e.Handled = true;
                txtHaku.Focus();
                txtHaku.SelectAll();
                return;
            }

            // Ctrl+K: Kanavat
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.K)
            {
                e.Handled = true;
                if (btnKanavat.Flyout?.IsOpen == true)
                {
                    btnKanavat.Flyout.Hide();
                    SiirraFokusOhjelmalistaan();
                }
                else
                {
                    btnKanavat.Flyout?.ShowAt(btnKanavat);
                }
                return;
            }

            // Ctrl+P: Hae päivämäärällä
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.P)
            {
                e.Handled = true;
                vm.HaePaivalla = !vm.HaePaivalla;
                if (vm.HaePaivalla)
                {
                    vm.HaeValilla = false;
                    Dispatcher.UIThread.Post(() => PalautaFokusKalenterikenttaan(dtpPaiva, forceRefocus: false), DispatcherPriority.Input);
                }
                return;
            }

            // Ctrl+A: Hae välillä
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.A && !txtHaku.IsFocused)
            {
                e.Handled = true;
                vm.HaeValilla = !vm.HaeValilla;
                if (vm.HaeValilla)
                {
                    vm.HaePaivalla = false;
                    FokusoiValiKentta(vm, dtpAlku, dtpAlkuFlyout);
                }
                return;
            }

            // Ctrl+Delete: Tyhjennä hakukenttä
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.Delete)
            {
                e.Handled = true;
                vm.Haku = "";
                return;
            }

            // Ctrl+Backspace: Tyhjennä kaikki suodattimet
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.Back)
            {
                e.Handled = true;
                vm.TyhjennaCommand.Execute(null);
                return;
            }

            // Ctrl+T: Uusi välilehti
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.T)
            {
                e.Handled = true;
                vm.LisaaValilehti();
                return;
            }

            // Ctrl+W: Sulje välilehti
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.W)
            {
                e.Handled = true;
                vm.SuljeValilehti(vm.AktiivinenValilehti);
                return;
            }

            // Ctrl+Tab / Ctrl+Shift+Tab: Välilehtien vaihto
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.Tab)
            {
                e.Handled = true;
                if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                    vm.EdellinenValilehti();
                else
                    vm.SeuraavaValilehti();
                return;
            }

            // Ctrl+1..9 Siirry suoraan välilehteen
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
            {
                int tabIdx = -1;
                if (e.Key >= Key.D1 && e.Key <= Key.D9) tabIdx = (int)e.Key - (int)Key.D1;
                else if (e.Key >= Key.NumPad1 && e.Key <= Key.NumPad9) tabIdx = (int)e.Key - (int)Key.NumPad1;

                if (tabIdx >= 0)
                {
                    e.Handled = true;
                    vm.ValitseValilehti(tabIdx);
                    return;
                }
            }
        }

        // F1-F12: Kopiointipikanäppäimet (pois lukien F6 sarakeotsikkonavigointi ja käsitellyt pikanäppäimet)
        if (!e.Handled && e.KeyModifiers == KeyModifiers.None && e.Key >= Key.F1 && e.Key <= Key.F12 && e.Key != Key.F6)
        {
            if (SovellusAsetukset.Pikanappaimet.TryGetValue(e.Key, out string? malline) &&
                !string.IsNullOrWhiteSpace(malline))
            {
                var valitut = OhjelmaGrid.SelectedItems;
                if (valitut != null && valitut.Count > 0)
                {
                    var lines = new List<string>();
                    foreach (var item in valitut)
                    {
                        if (item is TvlrRow row)
                        {
                            string teksti = malline
                                .Replace("{NIMI}", row.Nimi)
                                .Replace("{PVM}", row.PaivaStr)
                                .Replace("{KANAVA}", row.VerkkoNimi)
                                .Replace("{KELLO}", row.KelloStr)
                                .Replace("{KESTO}", row.KestoStr)
                                .Replace("{TOIMITUS}", row.TEKI);
                            lines.Add(teksti);
                        }
                    }

                    if (lines.Count > 0)
                    {
                        IClipboard? clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                        if (clipboard != null)
                        {
                            await clipboard.SetTextAsync(string.Join(Environment.NewLine, lines));

                            if (DataContext is MainWindowViewModel vm2)
                            {
                                vm2.StatusTeksti = lines.Count == 1
                                    ? $"Kopioitu leikepöydälle: {lines[0]}"
                                    : $"Kopioitu {lines.Count} ohjelmaa leikepöydälle.";
                            }
                        }

                        e.Handled = true;
                    }
                }
            }
        }
    }
}
