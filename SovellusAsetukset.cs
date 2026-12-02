using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TVLR_Selain_3;

public partial class SovellusAsetukset : ObservableObject
{
    private static readonly Color DefaultAccentColor = Color.FromRgb(0x00, 0x78, 0xD7);
    private static readonly Color DefaultLightTextColor = Color.FromRgb(0x00, 0x00, 0x00);
    private static readonly Color DefaultDarkTextColor = Color.FromRgb(0xDC, 0xDC, 0xDC);
    private static readonly IBrush LightTextFg = new ImmutableSolidColorBrush(DefaultLightTextColor);
    private static readonly IBrush DarkTextFg = new ImmutableSolidColorBrush(DefaultDarkTextColor);
    private static readonly FontFamily DefaultModernFont = new("Inter, Segoe UI, Arial, sans-serif");

    public static SovellusAsetukset Instance { get; } = new();

    [ObservableProperty] private bool _ainaPaalla = false;
    [ObservableProperty] private int _teema = 1; // 0 = Vaalea, 1 = Tumma
    [ObservableProperty] private string _korostusVariHex = "#0078D7";
    [ObservableProperty] private string _tekstiVariHex = "";
    [ObservableProperty] private string _kayttoliittymaFonttiNimi = "Oletus";
    [ObservableProperty] private double _hakutuloksetFonttikoko = 13.0;
    [ObservableProperty] private bool _autoPaivitys = true;
    [ObservableProperty] private bool _naytaPikanappainAlleviivaus = false;
    [ObservableProperty] private bool _tallennaValilehdet = true;
    [ObservableProperty] private bool _automaattinenSarakeLeveys = true;
    public double IkkunaLeveys { get; set; } = 1910;
    public double IkkunaKorkeus { get; set; } = 720;
    public int IkkunaTila { get; set; } = 0; // 0 = Normal, 1 = Maximized

    public static Dictionary<Key, string> Pikanappaimet { get; set; } = new();

    private readonly string AsetusTiedosto = Path.Combine(AppContext.BaseDirectory, "asetukset.ini");

    private Color _cachedAccentColor = DefaultAccentColor;
    private IBrush _cachedAccentBrush = new ImmutableSolidColorBrush(DefaultAccentColor);
    private Color _cachedTextColor = DefaultDarkTextColor;
    private IBrush _cachedTextBrush = DarkTextFg;
    private IBrush _cachedSecondaryTextBrush = Brushes.Gray;
    private bool _hasCustomTextColor;
    private bool _hasCustomTextColorResources;
    private string _cachedFontName = "Oletus";
    private FontFamily _cachedFontFamily = DefaultModernFont;
    private List<string>? _saatavillaOlevatFontit;

    public IReadOnlyList<string> SaatavillaOlevatFontit
    {
        get
        {
            if (_saatavillaOlevatFontit == null)
            {
                var lista = new List<string> { "Oletus" };
                try
                {
                    var installed = FontManager.Current.SystemFonts
                        .Select(f => f.Name)
                        .Where(n => !string.IsNullOrWhiteSpace(n))
                        .Distinct(StringComparer.CurrentCultureIgnoreCase)
                        .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase);
                    lista.AddRange(installed);
                }
                catch { }
                _saatavillaOlevatFontit = lista;
            }

            if (!string.IsNullOrWhiteSpace(KayttoliittymaFonttiNimi) &&
                !_saatavillaOlevatFontit.Contains(KayttoliittymaFonttiNimi, StringComparer.CurrentCultureIgnoreCase))
            {
                _saatavillaOlevatFontit.Insert(1, KayttoliittymaFonttiNimi);
            }
            return _saatavillaOlevatFontit;
        }
    }

    partial void OnTeemaChanged(int value) => KaytaTeemaa();

    partial void OnKorostusVariHexChanged(string value)
    {
        PaivitaKorostusVari(value);
        if (Application.Current != null)
        {
            Application.Current.Resources["TvlrValintaTausta"] = _cachedAccentBrush;
        }
        OnPropertyChanged(nameof(ValintaTausta));
        OnPropertyChanged(nameof(KorostusVariRgbTeksti));
        OnPropertyChanged(nameof(KorostusVariNayttoHex));
    }

    partial void OnTekstiVariHexChanged(string value)
    {
        PaivitaTekstiVari(value);
        PaivitaTekstiVariResurssit();
        SynkronoiTeemaResurssit();
        NotifyTextColorProperties();
    }

    private void NotifyTextColorProperties()
    {
        OnPropertyChanged(nameof(TekstiVari));
        OnPropertyChanged(nameof(ToissijainenTekstiVari));
        OnPropertyChanged(nameof(TekstiVariRgbTeksti));
        OnPropertyChanged(nameof(TekstiVariNayttoHex));
    }

    partial void OnKayttoliittymaFonttiNimiChanged(string value)
    {
        string target = string.IsNullOrWhiteSpace(value) ? "Oletus" : value.Trim();
        if (!string.Equals(_cachedFontName, target, StringComparison.Ordinal))
        {
            _cachedFontName = target;
            _cachedFontFamily = string.Equals(target, "Oletus", StringComparison.OrdinalIgnoreCase)
                ? DefaultModernFont
                : new FontFamily($"{target}, Segoe UI Emoji, Segoe UI Symbol, sans-serif");
        }
        OnPropertyChanged(nameof(KayttoliittymaFontti));
    }

    private void PaivitaKorostusVari(string? hex)
    {
        if (!string.IsNullOrWhiteSpace(hex) && Color.TryParse(hex.Trim(), out var parsed))
        {
            var opaque = Color.FromRgb(parsed.R, parsed.G, parsed.B);
            if (opaque != _cachedAccentColor)
            {
                _cachedAccentColor = opaque;
                _cachedAccentBrush = new ImmutableSolidColorBrush(opaque);
            }
        }
        else
        {
            _cachedAccentColor = DefaultAccentColor;
            _cachedAccentBrush = new ImmutableSolidColorBrush(DefaultAccentColor);
        }
    }

    private void PaivitaTekstiVari(string? hex)
    {
        if (!string.IsNullOrWhiteSpace(hex) && Color.TryParse(hex.Trim(), out var parsed))
        {
            var opaque = Color.FromRgb(parsed.R, parsed.G, parsed.B);
            _hasCustomTextColor = true;
            if (opaque != _cachedTextColor || _cachedSecondaryTextBrush == Brushes.Gray)
            {
                _cachedTextColor = opaque;
                _cachedTextBrush = new ImmutableSolidColorBrush(opaque);
                _cachedSecondaryTextBrush = new ImmutableSolidColorBrush(Color.FromArgb(0xD0, opaque.R, opaque.G, opaque.B));
            }
        }
        else
        {
            _hasCustomTextColor = false;
            bool light = Teema == 0;
            _cachedTextColor = light ? DefaultLightTextColor : DefaultDarkTextColor;
            _cachedTextBrush = light ? LightTextFg : DarkTextFg;
            _cachedSecondaryTextBrush = Brushes.Gray;
        }
    }

    private static readonly string[] PrimaryTextColorKeys =
    {
        "TextFillColorPrimary",
        "SystemBaseHighColor"
    };

    private static readonly string[] PrimaryTextBrushKeys =
    {
        "TextFillColorPrimaryBrush",
        "SystemControlForegroundBaseHighBrush",
        "SystemControlPageTextBaseHighBrush",
        "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed",
        "RepeatButtonForeground", "RepeatButtonForegroundPointerOver", "RepeatButtonForegroundPressed",
        "ToggleButtonForeground", "ToggleButtonForegroundPointerOver", "ToggleButtonForegroundPressed",
        "ToggleButtonForegroundChecked", "ToggleButtonForegroundCheckedPointerOver", "ToggleButtonForegroundCheckedPressed",
        "DropDownButtonForegroundSecondary", "DropDownButtonForegroundSecondaryPointerOver", "DropDownButtonForegroundSecondaryPressed",
        "CheckBoxForegroundUnchecked", "CheckBoxForegroundUncheckedPointerOver", "CheckBoxForegroundUncheckedPressed",
        "CheckBoxForegroundChecked", "CheckBoxForegroundCheckedPointerOver", "CheckBoxForegroundCheckedPressed",
        "CheckBoxForegroundIndeterminate", "CheckBoxForegroundIndeterminatePointerOver", "CheckBoxForegroundIndeterminatePressed",
        "ComboBoxForeground", "ComboBoxForegroundFocused", "ComboBoxForegroundFocusedPressed",
        "ComboBoxDropDownGlyphForeground", "ComboBoxDropDownGlyphForegroundFocused", "ComboBoxDropDownGlyphForegroundFocusedPressed",
        "ComboBoxItemForeground", "ComboBoxItemForegroundPointerOver", "ComboBoxItemForegroundPressed",
        "ComboBoxItemForegroundSelected", "ComboBoxItemForegroundSelectedPointerOver", "ComboBoxItemForegroundSelectedPressed",
        "ListBoxItemForeground",
        "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused",
        "TextControlButtonForeground", "TextControlButtonForegroundPointerOver", "TextControlButtonForegroundPressed",
        "CalendarDatePickerForeground", "CalendarDatePickerTextForeground", "CalendarDatePickerTextForegroundSelected",
        "CalendarDatePickerCalendarIconForeground",
        "CalendarForeground", "CalendarCalendarItemForeground",
        "CalendarNavigationButtonForegroundPointerOver", "CalendarNavigationButtonForegroundPressed",
        "ToolTipForeground",
        "DataGridColumnHeaderForegroundBrush"
    };

    private static readonly string[] SecondaryTextBrushKeys =
    {
        "TextFillColorSecondaryBrush",
        "TextFillColorTertiaryBrush",
        "SystemControlForegroundBaseMediumBrush",
        "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused",
        "ComboBoxPlaceHolderForeground", "ComboBoxPlaceHolderForegroundFocusedPressed",
        "CalendarOutOfScopeForeground"
    };

    private static readonly string[] DisabledTextBrushKeys =
    {
        "TextFillColorDisabledBrush",
        "ButtonForegroundDisabled",
        "RepeatButtonForegroundDisabled",
        "ToggleButtonForegroundDisabled",
        "CheckBoxForegroundUncheckedDisabled", "CheckBoxForegroundCheckedDisabled", "CheckBoxForegroundIndeterminateDisabled",
        "ComboBoxForegroundDisabled", "ComboBoxDropDownGlyphForegroundDisabled", "ComboBoxItemForegroundDisabled", "ComboBoxItemForegroundSelectedDisabled",
        "ListBoxItemForegroundDisabled",
        "TextControlForegroundDisabled", "TextControlPlaceholderForegroundDisabled",
        "CalendarDatePickerForegroundDisabled", "CalendarDatePickerTextForegroundDisabled", "CalendarDatePickerCalendarIconForegroundDisabled",
        "CalendarWeekDayForegroundDisabled", "CalendarBlackoutForeground"
    };

    private void PaivitaTekstiVariResurssit()
    {
        var app = Application.Current;
        if (app == null) return;

        var res = app.Resources;
        if (!_hasCustomTextColor)
        {
            if (!_hasCustomTextColorResources) return;
            foreach (var key in PrimaryTextColorKeys) res.Remove(key);
            res.Remove("TextFillColorSecondary");
            res.Remove("TextFillColorTertiary");
            res.Remove("TextFillColorDisabled");
            foreach (var key in PrimaryTextBrushKeys) res.Remove(key);
            foreach (var key in SecondaryTextBrushKeys) res.Remove(key);
            foreach (var key in DisabledTextBrushKeys) res.Remove(key);
            _hasCustomTextColorResources = false;
            return;
        }

        Color c = _cachedTextColor;
        Color secColor = Color.FromArgb(0xC5, c.R, c.G, c.B);
        Color terColor = Color.FromArgb(0x98, c.R, c.G, c.B);
        Color disColor = Color.FromArgb(0x70, c.R, c.G, c.B);

        IBrush secBrush = new ImmutableSolidColorBrush(secColor);
        IBrush disBrush = new ImmutableSolidColorBrush(disColor);

        foreach (var key in PrimaryTextColorKeys) res[key] = c;
        res["TextFillColorSecondary"] = secColor;
        res["TextFillColorTertiary"] = terColor;
        res["TextFillColorDisabled"] = disColor;

        foreach (var key in PrimaryTextBrushKeys) res[key] = _cachedTextBrush;
        foreach (var key in SecondaryTextBrushKeys) res[key] = secBrush;
        foreach (var key in DisabledTextBrushKeys) res[key] = disBrush;
        _hasCustomTextColorResources = true;
    }

    private static string MuotoileRgb(Color c) => $"RGB({c.R}, {c.G}, {c.B})";
    private static string MuotoileHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public Color HaeKorostusVari() => _cachedAccentColor;
    public Color HaeTekstiVari() => _cachedTextColor;

    public string KorostusVariRgbTeksti => MuotoileRgb(_cachedAccentColor);
    public string KorostusVariNayttoHex => MuotoileHex(_cachedAccentColor);

    public string TekstiVariRgbTeksti => MuotoileRgb(_cachedTextColor);
    public string TekstiVariNayttoHex => MuotoileHex(_cachedTextColor);

    public void Lataa()
    {
        if (!File.Exists(AsetusTiedosto))
        {
            KaytaTeemaa();
            return;
        }

        foreach (var rivi in File.ReadAllLines(AsetusTiedosto))
        {
            var osat = rivi.Split('=', 2);
            if (osat.Length != 2) continue;
            var avain = osat[0].Trim();
            var arvo = osat[1].Trim();

            if (avain.Equals("AinaPaalla", StringComparison.OrdinalIgnoreCase) && bool.TryParse(arvo, out bool ap)) AinaPaalla = ap;
            if (avain.Equals("Teema", StringComparison.OrdinalIgnoreCase) && int.TryParse(arvo, out int tm)) Teema = (tm == 0 ? 0 : 1);
            if (avain.Equals("KorostusVariHex", StringComparison.OrdinalIgnoreCase) && Color.TryParse(arvo, out var c))
                KorostusVariHex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            if (avain.Equals("TekstiVariHex", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(arvo) && Color.TryParse(arvo, out var tc))
                TekstiVariHex = $"#{tc.R:X2}{tc.G:X2}{tc.B:X2}";
            if (avain.Equals("KayttoliittymaFonttiNimi", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(arvo))
                KayttoliittymaFonttiNimi = arvo;
            if (avain.Equals("HakutuloksetFonttikoko", StringComparison.OrdinalIgnoreCase) && double.TryParse(arvo, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double fs) && fs is >= 10 and <= 22) HakutuloksetFonttikoko = fs;
            if (avain.Equals("AutoPaivitys", StringComparison.OrdinalIgnoreCase) && bool.TryParse(arvo, out bool aup)) AutoPaivitys = aup;
            if (avain.Equals("NaytaPikanappainAlleviivaus", StringComparison.OrdinalIgnoreCase) && bool.TryParse(arvo, out bool npa)) NaytaPikanappainAlleviivaus = npa;
            if (avain.Equals("TallennaValilehdet", StringComparison.OrdinalIgnoreCase) && bool.TryParse(arvo, out bool tvl)) TallennaValilehdet = tvl;
            if (avain.Equals("AutomaattinenSarakeLeveys", StringComparison.OrdinalIgnoreCase) && bool.TryParse(arvo, out bool asl)) AutomaattinenSarakeLeveys = asl;
            if (avain.Equals("IkkunaLeveys", StringComparison.OrdinalIgnoreCase) && double.TryParse(arvo, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double w) && w >= 400) IkkunaLeveys = w;
            if (avain.Equals("IkkunaKorkeus", StringComparison.OrdinalIgnoreCase) && double.TryParse(arvo, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double h) && h >= 300) IkkunaKorkeus = h;
            if (avain.Equals("IkkunaTila", StringComparison.OrdinalIgnoreCase) && int.TryParse(arvo, out int tila)) IkkunaTila = tila;

            if (avain.StartsWith("Pikanappain_", StringComparison.OrdinalIgnoreCase))
            {
                string nappainNimi = avain.Substring("Pikanappain_".Length);
                if (Enum.TryParse<Key>(nappainNimi, true, out var nappain))
                {
                    Pikanappaimet[nappain] = arvo.Replace("\\n", "\n");
                }
            }
        }

        KaytaTeemaa();
    }

    public void Tallenna()
    {
        var rivit = new List<string>
        {
            $"AinaPaalla={AinaPaalla}",
            $"Teema={Teema}",
            $"KorostusVariHex={KorostusVariHex}",
            $"TekstiVariHex={TekstiVariHex}",
            $"KayttoliittymaFonttiNimi={KayttoliittymaFonttiNimi}",
            $"HakutuloksetFonttikoko={HakutuloksetFonttikoko.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
            $"AutoPaivitys={AutoPaivitys}",
            $"NaytaPikanappainAlleviivaus={NaytaPikanappainAlleviivaus}",
            $"TallennaValilehdet={TallennaValilehdet}",
            $"AutomaattinenSarakeLeveys={AutomaattinenSarakeLeveys}",
            $"IkkunaLeveys={IkkunaLeveys.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
            $"IkkunaKorkeus={IkkunaKorkeus.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
            $"IkkunaTila={IkkunaTila}"
        };

        foreach (var kv in Pikanappaimet)
        {
            rivit.Add($"Pikanappain_{kv.Key}={kv.Value.Replace("\n", "\\n")}");
        }

        File.WriteAllLines(AsetusTiedosto, rivit, Encoding.UTF8);
        KaytaTeemaa();
    }

    public void KaytaTeemaa()
    {
        var app = Application.Current;
        if (app != null)
        {
            app.RequestedThemeVariant = Teema == 0 ? ThemeVariant.Light : ThemeVariant.Dark;
        }

        PaivitaTekstiVari(TekstiVariHex);
        PaivitaTekstiVariResurssit();
        SynkronoiTeemaResurssit();

        OnPropertyChanged(nameof(IkkunanTausta));
        OnPropertyChanged(nameof(RiviTausta));
        OnPropertyChanged(nameof(ParillinenRiviTausta));
        OnPropertyChanged(nameof(TekstiVari));
        OnPropertyChanged(nameof(ToissijainenTekstiVari));
        OnPropertyChanged(nameof(TekstiVariRgbTeksti));
        OnPropertyChanged(nameof(TekstiVariNayttoHex));
        OnPropertyChanged(nameof(GridViivaVari));
        OnPropertyChanged(nameof(OtsikkoTausta));
        OnPropertyChanged(nameof(ValintaTausta));
        OnPropertyChanged(nameof(KayttoliittymaFontti));
    }

    public void SynkronoiTeemaResurssit()
    {
        var app = Application.Current;
        if (app == null) return;
        var res = app.Resources;
        res["TvlrIkkunanTausta"] = IkkunanTausta;
        res["TvlrRiviTausta"] = RiviTausta;
        res["TvlrParillinenRiviTausta"] = ParillinenRiviTausta;
        res["TvlrTekstiVari"] = TekstiVari;
        res["TvlrToissijainenTekstiVari"] = ToissijainenTekstiVari;
        res["TvlrGridViivaVari"] = GridViivaVari;
        res["TvlrOtsikkoTausta"] = OtsikkoTausta;
        res["TvlrValintaTausta"] = ValintaTausta;
    }

    private static readonly IBrush LightWindowBg = new ImmutableSolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0));
    private static readonly IBrush DarkWindowBg = new ImmutableSolidColorBrush(Color.FromRgb(0x18, 0x18, 0x18));

    private static readonly IBrush LightRowBg = new ImmutableSolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
    private static readonly IBrush DarkRowBg = new ImmutableSolidColorBrush(Color.FromRgb(0x18, 0x18, 0x18));

    private static readonly IBrush LightEvenRowBg = new ImmutableSolidColorBrush(Color.FromRgb(0xF8, 0xF8, 0xF8));
    private static readonly IBrush DarkEvenRowBg = new ImmutableSolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));

    private static readonly IBrush LightGridLineBg = new ImmutableSolidColorBrush(Color.FromRgb(0xA0, 0xA0, 0xA0));
    private static readonly IBrush DarkGridLineBg = new ImmutableSolidColorBrush(Color.FromRgb(0x40, 0x40, 0x40));

    private static readonly IBrush LightHeaderBg = new ImmutableSolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0));
    private static readonly IBrush DarkHeaderBg = new ImmutableSolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20));

    public IBrush IkkunanTausta => Teema == 0 ? LightWindowBg : DarkWindowBg;
    public IBrush RiviTausta => Teema == 0 ? LightRowBg : DarkRowBg;
    public IBrush ParillinenRiviTausta => Teema == 0 ? LightEvenRowBg : DarkEvenRowBg;
    public IBrush TekstiVari => _cachedTextBrush;
    public IBrush ToissijainenTekstiVari => _cachedSecondaryTextBrush;
    public IBrush GridViivaVari => Teema == 0 ? LightGridLineBg : DarkGridLineBg;
    public IBrush OtsikkoTausta => Teema == 0 ? LightHeaderBg : DarkHeaderBg;
    public IBrush ValintaTausta => _cachedAccentBrush;
    public FontFamily KayttoliittymaFontti => _cachedFontFamily;
}
