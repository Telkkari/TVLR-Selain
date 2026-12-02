using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace TVLR_Selain_3;

public partial class AsetuksetWindow : Window
{
    public AsetuksetWindow()
    {
        InitializeComponent();
        DataContext = SovellusAsetukset.Instance;

        AddHandler(InputElement.KeyDownEvent, (sender, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        }, RoutingStrategies.Tunnel);
    }

    private void Tallenna_Click(object? sender, RoutedEventArgs e)
    {
        SovellusAsetukset.Instance.Tallenna();
        Close();
    }

    private async void ValitseKorostusVari_Click(object? sender, RoutedEventArgs e)
    {
        var nykyinen = SovellusAsetukset.Instance.HaeKorostusVari();
        var valittu = await NaytaVariValitsinAsync(nykyinen, "Muokkaa korostusväriä");
        if (valittu is Color c)
        {
            SovellusAsetukset.Instance.KorostusVariHex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        }
    }

    private async void ValitseTekstiVari_Click(object? sender, RoutedEventArgs e)
    {
        var nykyinen = SovellusAsetukset.Instance.HaeTekstiVari();
        var valittu = await NaytaVariValitsinAsync(nykyinen, "Muokkaa fontin väriä");
        if (valittu is Color c)
        {
            SovellusAsetukset.Instance.TekstiVariHex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        }
    }

    private async Task<Color?> NaytaVariValitsinAsync(Color initialColor, string title)
    {
        var tcs = new TaskCompletionSource<Color?>();

        var dialog = new Window
        {
            Title = title,
            Icon = Icon,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FontFamily = SovellusAsetukset.Instance.KayttoliittymaFontti,
            Foreground = SovellusAsetukset.Instance.TekstiVari,
            Background = SovellusAsetukset.Instance.IkkunanTausta
        };

        RgbToHsl(initialColor, out double hue, out double sat, out double lum);
        Color currentColor = Color.FromRgb(initialColor.R, initialColor.G, initialColor.B);
        bool updating = false;

        const int specW = 220;
        const int specH = 180;
        const int lumW = 24;
        const int lumH = 180;

        var specBitmap = new WriteableBitmap(new PixelSize(specW, specH), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        var lumBitmap = new WriteableBitmap(new PixelSize(lumW, lumH), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);

        // Täytetään HSL-spektrin taustabittikartta kerran
        RenderSpectrumBitmap(specBitmap, specW, specH);

        var specImage = new Image { Source = specBitmap, Width = specW, Height = specH, Stretch = Stretch.Fill };
        var lumImage = new Image { Source = lumBitmap, Width = lumW, Height = lumH, Stretch = Stretch.Fill };

        var specCrosshairH = new Line { Stroke = Brushes.White, StrokeThickness = 1.5, IsHitTestVisible = false };
        var specCrosshairV = new Line { Stroke = Brushes.White, StrokeThickness = 1.5, IsHitTestVisible = false };
        var specCursorCircle = new Ellipse { Width = 10, Height = 10, Stroke = Brushes.Black, StrokeThickness = 1.5, Fill = Brushes.Transparent, IsHitTestVisible = false };
        var specOverlay = new Canvas { Width = specW, Height = specH, Background = Brushes.Transparent };
        specOverlay.Children.Add(specCrosshairH);
        specOverlay.Children.Add(specCrosshairV);
        specOverlay.Children.Add(specCursorCircle);

        var lumMarker = new Border { Width = lumW + 4, Height = 5, Background = Brushes.White, BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), IsHitTestVisible = false };
        var lumOverlay = new Canvas { Width = lumW, Height = lumH, Background = Brushes.Transparent };
        lumOverlay.Children.Add(lumMarker);

        var newPreviewBrush = new SolidColorBrush(currentColor);
        var newPreview = new Border
        {
            Width = 72,
            Height = 48,
            BorderBrush = SovellusAsetukset.Instance.GridViivaVari,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Background = newPreviewBrush
        };
        var oldPreview = new Border
        {
            Width = 72,
            Height = 24,
            BorderBrush = SovellusAsetukset.Instance.GridViivaVari,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(initialColor)
        };

        var numR = new NumericUpDown { Minimum = 0, Maximum = 255, Increment = 1, FormatString = "0", Width = 115 };
        var numG = new NumericUpDown { Minimum = 0, Maximum = 255, Increment = 1, FormatString = "0", Width = 115 };
        var numB = new NumericUpDown { Minimum = 0, Maximum = 255, Increment = 1, FormatString = "0", Width = 115 };
        var txtHex = new TextBox { Width = 115, MaxLength = 7 };
        var lumPixels = new int[lumW * lumH];

        void SyncUiFromHsl()
        {
            updating = true;
            currentColor = HslToRgb(hue, sat, lum);
            RenderLuminanceBitmap(lumBitmap, lumPixels, lumW, lumH, hue, sat);
            lumImage.InvalidateVisual();

            newPreviewBrush.Color = currentColor;
            numR.Value = currentColor.R;
            numG.Value = currentColor.G;
            numB.Value = currentColor.B;
            txtHex.Text = $"#{currentColor.R:X2}{currentColor.G:X2}{currentColor.B:X2}";

            double cx = Math.Clamp(hue / 360.0, 0, 1) * (specW - 1);
            double cy = Math.Clamp(1.0 - sat, 0, 1) * (specH - 1);
            specCrosshairH.StartPoint = new Point(Math.Max(0, cx - 7), cy);
            specCrosshairH.EndPoint = new Point(Math.Min(specW, cx + 7), cy);
            specCrosshairV.StartPoint = new Point(cx, Math.Max(0, cy - 7));
            specCrosshairV.EndPoint = new Point(cx, Math.Min(specH, cy + 7));
            Canvas.SetLeft(specCursorCircle, cx - 5);
            Canvas.SetTop(specCursorCircle, cy - 5);

            double ly = Math.Clamp(1.0 - lum, 0, 1) * (lumH - 1);
            Canvas.SetLeft(lumMarker, -2);
            Canvas.SetTop(lumMarker, Math.Clamp(ly - 2.5, 0, lumH - 5));
            updating = false;
        }

        void SyncUiFromRgb(Color rgb)
        {
            updating = true;
            currentColor = rgb;
            RgbToHsl(rgb, out double newH, out double newS, out double newL);
            if (newS > 0.001) hue = newH;
            if (newL is > 0.001 and < 0.999) sat = newS;
            lum = newL;
            updating = false;
            SyncUiFromHsl();
        }

        SyncUiFromHsl();

        bool draggingSpec = false;
        void UpdateSpecFromPoint(Point p)
        {
            hue = Math.Clamp(p.X / specW, 0, 0.9999) * 360.0;
            sat = 1.0 - Math.Clamp(p.Y / specH, 0, 1);
            SyncUiFromHsl();
        }
        specOverlay.PointerPressed += (_, ev) =>
        {
            if (ev.GetCurrentPoint(specOverlay).Properties.IsLeftButtonPressed)
            {
                draggingSpec = true;
                try { ev.Pointer.Capture(specOverlay); } catch { }
                UpdateSpecFromPoint(ev.GetPosition(specOverlay));
            }
        };
        specOverlay.PointerMoved += (_, ev) => { if (draggingSpec) UpdateSpecFromPoint(ev.GetPosition(specOverlay)); };
        specOverlay.PointerReleased += (_, ev) =>
        {
            draggingSpec = false;
            try { ev.Pointer.Capture(null); } catch { }
        };

        bool draggingLum = false;
        void UpdateLumFromPoint(Point p)
        {
            lum = 1.0 - Math.Clamp(p.Y / lumH, 0, 1);
            SyncUiFromHsl();
        }
        lumOverlay.PointerPressed += (_, ev) =>
        {
            if (ev.GetCurrentPoint(lumOverlay).Properties.IsLeftButtonPressed)
            {
                draggingLum = true;
                try { ev.Pointer.Capture(lumOverlay); } catch { }
                UpdateLumFromPoint(ev.GetPosition(lumOverlay));
            }
        };
        lumOverlay.PointerMoved += (_, ev) => { if (draggingLum) UpdateLumFromPoint(ev.GetPosition(lumOverlay)); };
        lumOverlay.PointerReleased += (_, ev) =>
        {
            draggingLum = false;
            try { ev.Pointer.Capture(null); } catch { }
        };

        void OnRgbBoxChanged(object? s, NumericUpDownValueChangedEventArgs ev)
        {
            if (updating) return;
            byte r = (byte)Math.Clamp((int)(numR.Value ?? currentColor.R), 0, 255);
            byte g = (byte)Math.Clamp((int)(numG.Value ?? currentColor.G), 0, 255);
            byte b = (byte)Math.Clamp((int)(numB.Value ?? currentColor.B), 0, 255);
            SyncUiFromRgb(Color.FromRgb(r, g, b));
        }
        numR.ValueChanged += OnRgbBoxChanged;
        numG.ValueChanged += OnRgbBoxChanged;
        numB.ValueChanged += OnRgbBoxChanged;

        txtHex.TextChanged += (_, _) =>
        {
            if (updating) return;
            string raw = (txtHex.Text ?? "").Trim();
            if (!raw.StartsWith("#")) raw = "#" + raw;
            if ((raw.Length == 7 || raw.Length == 9) && Color.TryParse(raw, out var parsed))
            {
                SyncUiFromRgb(Color.FromRgb(parsed.R, parsed.G, parsed.B));
            }
        };

        // Vasemman reunan pikavärit (Paintin perusvärien tapaan)
        string[] presetHexes =
        {
            "#0078D7", "#0099BC", "#107C41", "#498205",
            "#744DA9", "#881798", "#E3008C", "#D13438",
            "#CA5010", "#E6A100", "#00B7C3", "#2D7D9A",
            "#FFFFFF", "#DCDCDC", "#808080", "#000000"
        };
        var presetGrid = new UniformGrid { Columns = 4, Rows = 4, Width = 128, Height = 128 };
        foreach (var hex in presetHexes)
        {
            var c = Color.Parse(hex);
            var btn = new Button
            {
                Width = 28,
                Height = 28,
                Margin = new Thickness(2),
                Padding = new Thickness(0),
                Background = new SolidColorBrush(c),
                BorderBrush = SovellusAsetukset.Instance.GridViivaVari,
                BorderThickness = new Thickness(1)
            };
            ToolTip.SetTip(btn, hex);
            btn.Click += (_, _) => SyncUiFromRgb(c);
            presetGrid.Children.Add(btn);
        }

        var leftCol = new StackPanel { Spacing = 8 };
        leftCol.Children.Add(new TextBlock { Text = "Perusvärit:", FontSize = 12 });
        leftCol.Children.Add(presetGrid);
        leftCol.Children.Add(new TextBlock { Text = "Uusi / Nykyinen:", FontSize = 12, Margin = new Thickness(0, 6, 0, 0) });
        var swatchStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        swatchStack.Children.Add(new StackPanel
        {
            Spacing = 2,
            Children = { newPreview, oldPreview }
        });
        leftCol.Children.Add(swatchStack);

        var pickerBox = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var specContainer = new Border
        {
            BorderBrush = SovellusAsetukset.Instance.GridViivaVari,
            BorderThickness = new Thickness(1),
            Child = new Grid { Children = { specImage, specOverlay } }
        };
        var lumContainer = new Border
        {
            BorderBrush = SovellusAsetukset.Instance.GridViivaVari,
            BorderThickness = new Thickness(1),
            Child = new Grid { Children = { lumImage, lumOverlay } }
        };
        pickerBox.Children.Add(specContainer);
        pickerBox.Children.Add(lumContainer);

        var rgbGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"),
            RowSpacing = 8,
            ColumnSpacing = 8,
            Margin = new Thickness(0, 10, 0, 0)
        };
        void AddRgbRow(int row, string lblText, Control ctrl)
        {
            var lbl = new TextBlock { Text = lblText, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(lbl, row);
            Grid.SetColumn(lbl, 0);
            Grid.SetRow(ctrl, row);
            Grid.SetColumn(ctrl, 1);
            rgbGrid.Children.Add(lbl);
            rgbGrid.Children.Add(ctrl);
        }
        AddRgbRow(0, "Punainen (R):", numR);
        AddRgbRow(1, "Vihreä (G):", numG);
        AddRgbRow(2, "Sininen (B):", numB);
        AddRgbRow(3, "Hex-koodi:", txtHex);

        var rightCol = new StackPanel { Spacing = 8 };
        rightCol.Children.Add(pickerBox);
        rightCol.Children.Add(rgbGrid);

        var contentRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        contentRow.Children.Add(leftCol);
        contentRow.Children.Add(rightCol);

        var btnOk = new Button
        {
            Content = "Tallenna",
            Width = 100,
            Height = 32,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD7)),
            Foreground = Brushes.White
        };
        var btnCancel = new Button
        {
            Content = "Peruuta",
            Width = 100,
            Height = 32,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        btnOk.Click += (_, _) => { tcs.TrySetResult(currentColor); dialog.Close(); };
        btnCancel.Click += (_, _) => { tcs.TrySetResult(null); dialog.Close(); };

        var btnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Margin = new Thickness(0, 14, 0, 0)
        };
        btnRow.Children.Add(btnOk);
        btnRow.Children.Add(btnCancel);

        var rootPanel = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            Margin = new Thickness(18)
        };
        Grid.SetRow(contentRow, 0);
        Grid.SetRow(btnRow, 1);
        rootPanel.Children.Add(contentRow);
        rootPanel.Children.Add(btnRow);
        dialog.Content = rootPanel;

        dialog.AddHandler(InputElement.KeyDownEvent, (_, ke) =>
        {
            if (ke.Key == Key.Escape)
            {
                ke.Handled = true;
                tcs.TrySetResult(null);
                dialog.Close();
            }
            else if (ke.Key == Key.Enter)
            {
                ke.Handled = true;
                btnOk.Focus();
                tcs.TrySetResult(currentColor);
                dialog.Close();
            }
        }, RoutingStrategies.Tunnel);

        dialog.Closed += (_, _) => tcs.TrySetResult(null);
        await dialog.ShowDialog(this);
        return await tcs.Task;
    }

    private static void RenderSpectrumBitmap(WriteableBitmap bmp, int width, int height)
    {
        var pixels = new int[width * height];
        for (int y = 0; y < height; y++)
        {
            double s = 1.0 - (y / (double)(height - 1));
            int rowOffset = y * width;
            for (int x = 0; x < width; x++)
            {
                double h = (x / (double)width) * 360.0;
                var c = HslToRgb(h, s, 0.5);
                pixels[rowOffset + x] = unchecked((int)0xFF000000) | (c.R << 16) | (c.G << 8) | c.B;
            }
        }
        WriteBgraPixels(bmp, pixels, width, height);
    }

    private static void RenderLuminanceBitmap(WriteableBitmap bmp, int[] pixels, int width, int height, double h, double s)
    {
        for (int y = 0; y < height; y++)
        {
            double l = 1.0 - (y / (double)(height - 1));
            var c = HslToRgb(h, s, l);
            int bgra = unchecked((int)0xFF000000) | (c.R << 16) | (c.G << 8) | c.B;
            Array.Fill(pixels, bgra, y * width, width);
        }
        WriteBgraPixels(bmp, pixels, width, height);
    }

    private static void WriteBgraPixels(WriteableBitmap bmp, int[] pixels, int width, int height)
    {
        using var fb = bmp.Lock();
        if (fb.RowBytes == width * 4)
        {
            Marshal.Copy(pixels, 0, fb.Address, pixels.Length);
        }
        else
        {
            for (int y = 0; y < height; y++)
            {
                Marshal.Copy(pixels, y * width, fb.Address + y * fb.RowBytes, width);
            }
        }
    }

    private static Color HslToRgb(double h, double s, double l)
    {
        h = ((h % 360.0) + 360.0) % 360.0;
        double c = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
        double x = c * (1.0 - Math.Abs(((h / 60.0) % 2.0) - 1.0));
        double m = l - c / 2.0;

        double r1, g1, b1;
        if (h < 60) { r1 = c; g1 = x; b1 = 0; }
        else if (h < 120) { r1 = x; g1 = c; b1 = 0; }
        else if (h < 180) { r1 = 0; g1 = c; b1 = x; }
        else if (h < 240) { r1 = 0; g1 = x; b1 = c; }
        else if (h < 300) { r1 = x; g1 = 0; b1 = c; }
        else { r1 = c; g1 = 0; b1 = x; }

        byte r = (byte)Math.Clamp((int)Math.Round((r1 + m) * 255.0), 0, 255);
        byte g = (byte)Math.Clamp((int)Math.Round((g1 + m) * 255.0), 0, 255);
        byte b = (byte)Math.Clamp((int)Math.Round((b1 + m) * 255.0), 0, 255);
        return Color.FromRgb(r, g, b);
    }

    private static void RgbToHsl(Color color, out double h, out double s, out double l)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        l = (max + min) / 2.0;

        double d = max - min;
        if (d < 1e-6)
        {
            h = 0;
            s = 0;
            return;
        }

        s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);

        if (Math.Abs(max - r) < 1e-6)
            h = ((g - b) / d) + (g < b ? 6.0 : 0.0);
        else if (Math.Abs(max - g) < 1e-6)
            h = ((b - r) / d) + 2.0;
        else
            h = ((r - g) / d) + 4.0;

        h *= 60.0;
    }

    private void Tietoja_Click(object? sender, RoutedEventArgs e)
    {
        var popup = new Window
        {
            Title = "Tietoja",
            Width = 520,
            Height = 420,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FontFamily = SovellusAsetukset.Instance.KayttoliittymaFontti,
            Foreground = SovellusAsetukset.Instance.TekstiVari,
            Background = SovellusAsetukset.Instance.IkkunanTausta,
            Content = new TextBox
            {
                Text = "Datan lisenssi: CC0-lisenssi: ei tekijänoikeutta. Dataa voi lupaa pyytämättä kopioida, muokata, levittää ja esittää, mukaan lukien kaupallisessa tarkoituksessa.\n\nOhjelmatietojen lähteet:\n\nhttps://elavaarkisto.kokeile.yle.fi/data/\nhttps://telkussa.fi/\nhttps://web.archive.org/web/20160821021501/http://netello.fi/tv?MODULI_pvm=22012001\nhttps://files.mpoli.fi/software/TEXTS/TV-RADIO/\nhttps://web.archive.org/web/20000917221050/http://www.fi/tanaan/tv-opas/\nhttps://web.archive.org/web/19970817131201/http://www.freenet.hut.fi/ohjelmatiedot\nhttps://hs.fi/\nhttps://ohjelmatiedot.fi/\nTVLR-Selain 3.0.3\nTelkkari 2.12.2026",
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                Foreground = SovellusAsetukset.Instance.TekstiVari,
                Margin = new Thickness(10)
            }
        };
        popup.AddHandler(InputElement.KeyDownEvent, (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                popup.Close();
            }
        }, RoutingStrategies.Tunnel);
        popup.ShowDialog(this);
    }

    private void Pikanappaimet_Click(object? sender, RoutedEventArgs e)
    {
        PikanappaimetDialog.Nayta(this);
    }

    private async void Kopiointi_Click(object? sender, RoutedEventArgs e)
    {
        var popup = new Window
        {
            Title = "Kopiointipikanäppäimet",
            Width = 720,
            Height = 440,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FontFamily = SovellusAsetukset.Instance.KayttoliittymaFontti,
            Foreground = SovellusAsetukset.Instance.TekstiVari,
            Background = SovellusAsetukset.Instance.IkkunanTausta
        };

        popup.AddHandler(InputElement.KeyDownEvent, (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                popup.Close();
            }
        }, RoutingStrategies.Tunnel);

        var panel = new StackPanel { Margin = new Thickness(10), Spacing = 10 };
        panel.Children.Add(new TextBlock
        {
            Text = "Merkit: {NIMI} {PVM} {KANAVA} {KELLO} {KESTO} {TOIMITUS}\nEsim. \"{NIMI} ({PVM} {KANAVA})\" → Tuunilaisten maailmanvalloitus (20.4.1993 MTV3)",
            TextWrapping = TextWrapping.Wrap
        });

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var textboxes = new Dictionary<Key, TextBox>();

        for (int i = 1; i <= 12; i++)
        {
            Key key = Key.F1 + (i - 1);
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

            var lbl = new TextBlock
            {
                Text = key.ToString(),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 8)
            };
            Grid.SetRow(lbl, i - 1);
            Grid.SetColumn(lbl, 0);

            var txt = new TextBox { Margin = new Thickness(0, 0, 0, 8) };
            if (SovellusAsetukset.Pikanappaimet.TryGetValue(key, out string? val))
            {
                txt.Text = val;
            }

            Grid.SetRow(txt, i - 1);
            Grid.SetColumn(txt, 1);

            textboxes[key] = txt;
            grid.Children.Add(lbl);
            grid.Children.Add(txt);
        }

        var scroll = new ScrollViewer { Content = grid, Height = 280 };
        panel.Children.Add(scroll);

        var btnSave = new Button
        {
            Content = "Tallenna",
            Background = Brushes.DodgerBlue,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        btnSave.Click += (s, ev) =>
        {
            foreach (var kv in textboxes)
            {
                string txtVal = kv.Value.Text?.Trim() ?? "";
                if (string.IsNullOrEmpty(txtVal))
                {
                    SovellusAsetukset.Pikanappaimet.Remove(kv.Key);
                }
                else
                {
                    SovellusAsetukset.Pikanappaimet[kv.Key] = txtVal;
                }
            }
            SovellusAsetukset.Instance.Tallenna();
            popup.Close();
        };

        panel.Children.Add(btnSave);
        popup.Content = panel;
        await popup.ShowDialog(this);
    }
}
