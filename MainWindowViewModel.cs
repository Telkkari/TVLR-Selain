using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;

namespace TVLR_Selain_3;

/// <summary>
/// DataGrid-ystävällinen kokoelma, joka vaihtaa taustalistan viittauksen ja ilmoittaa yksittäisen Reset-tapahtuman
/// ilman koko DataGridCollectionViewin ja solukonttien uudelleenrakennusta.
/// </summary>
public sealed class ResettableRowCollection : IList<TvlrRow>, IList, INotifyCollectionChanged
{
    private static readonly NotifyCollectionChangedEventArgs ResetEventArgs = new(NotifyCollectionChangedAction.Reset);
    private List<TvlrRow> _items = new();

    public List<TvlrRow> Items => _items;

    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    public void ReplaceWith(List<TvlrRow> next)
    {
        _items = next ?? new List<TvlrRow>(0);
        CollectionChanged?.Invoke(this, ResetEventArgs);
    }

    public int Count => _items.Count;
    public bool IsReadOnly => true;
    public bool IsFixedSize => true;
    public bool IsSynchronized => false;
    public object SyncRoot => ((ICollection)_items).SyncRoot;

    public TvlrRow this[int index]
    {
        get => _items[index];
        set => throw new NotSupportedException();
    }

    object? IList.this[int index]
    {
        get => _items[index];
        set => throw new NotSupportedException();
    }

    public int IndexOf(TvlrRow item) => _items.IndexOf(item);
    public bool Contains(TvlrRow item) => _items.Contains(item);
    public void CopyTo(TvlrRow[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);
    public IEnumerator<TvlrRow> GetEnumerator() => _items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();

    int IList.Add(object? value) => throw new NotSupportedException();
    void IList.Clear() => throw new NotSupportedException();
    bool IList.Contains(object? value) => value is TvlrRow row && _items.Contains(row);
    int IList.IndexOf(object? value) => value is TvlrRow row ? _items.IndexOf(row) : -1;
    void IList.Insert(int index, object? value) => throw new NotSupportedException();
    void IList.Remove(object? value) => throw new NotSupportedException();
    void IList.RemoveAt(int index) => throw new NotSupportedException();
    void ICollection.CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
    void ICollection<TvlrRow>.Add(TvlrRow item) => throw new NotSupportedException();
    void ICollection<TvlrRow>.Clear() => throw new NotSupportedException();
    bool ICollection<TvlrRow>.Remove(TvlrRow item) => throw new NotSupportedException();
    void IList<TvlrRow>.Insert(int index, TvlrRow item) => throw new NotSupportedException();
    void IList<TvlrRow>.RemoveAt(int index) => throw new NotSupportedException();
}

public partial class KanavaValinta : ObservableObject
{
    public string Nimi { get; }
    private readonly Action<KanavaValinta> _onSelectionChanged;

    public KanavaValinta(string nimi, Action<KanavaValinta> onSelectionChanged)
    {
        Nimi = nimi;
        _onSelectionChanged = onSelectionChanged;
    }

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set { if (SetProperty(ref _isSelected, value)) _onSelectionChanged(this); }
    }
}

public partial class Valilehti : ObservableObject
{
    [ObservableProperty] private string _otsikko = "";
    public string Haku = "";
    public bool HaeKuvauksesta = false;
    public decimal VuosiArvo = 1996;
    public bool HaeVuodella = false;
    public string Toimitus = "Kaikki";
    public List<string> ValitutKanavat = new() { "Kaikki" };
    public DateTime? AlkuPvm = new DateTime(1985, 1, 1);
    public DateTime? LoppuPvm = new DateTime(2007, 12, 31);
    public bool HaeValilla = false;
    public DateTime? TarkkaPaiva = new DateTime(1996, 12, 31);
    public bool HaePaivalla = false;
    public int ViikonpaivaIndeksi = 0;
    public bool HaeViikonpaivalla = false;
    public string KelloAlkuText = "0:00";
    public string KelloLoppuText = "23:59";
    public bool HaeKellonajalla = false;

    public string Lajittelu = "date";
    public bool Laskeva = false;
    public string Korostus = "";

    public string MuistettuDocn = "";
    public DateTime? MuistettuPaiva = null;
    public List<TvlrRow>? TallennetutTulokset = null;
}

public class IstuntoTila
{
    public int AktiivinenIndeksi { get; set; }
    public List<ValilehtiTila> Valilehdet { get; set; } = new();
}

public class ValilehtiTila
{
    public string Haku { get; set; } = "";
    public bool HaeKuvauksesta { get; set; }
    public decimal VuosiArvo { get; set; } = 1996;
    public bool HaeVuodella { get; set; }
    public string Toimitus { get; set; } = "Kaikki";
    public List<string> ValitutKanavat { get; set; } = new() { "Kaikki" };
    public DateTime? AlkuPvm { get; set; } = new DateTime(1985, 1, 1);
    public DateTime? LoppuPvm { get; set; } = new DateTime(2007, 12, 31);
    public bool HaeValilla { get; set; }
    public DateTime? TarkkaPaiva { get; set; } = new DateTime(1996, 12, 31);
    public bool HaePaivalla { get; set; }
    public int ViikonpaivaIndeksi { get; set; }
    public bool HaeViikonpaivalla { get; set; }
    public string KelloAlkuText { get; set; } = "0:00";
    public string KelloLoppuText { get; set; } = "23:59";
    public bool HaeKellonajalla { get; set; }

    public string Lajittelu { get; set; } = "date";
    public bool Laskeva { get; set; }
    public string Korostus { get; set; } = "";

    public string MuistettuDocn { get; set; } = "";
    public DateTime? MuistettuPaiva { get; set; }
}

public partial class MainWindowViewModel : ObservableObject
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    private static readonly JsonSerializerOptions VersionJsonOptions = new() { PropertyNameCaseInsensitive = true };

    private SqliteConnection? _conn;
    private string _dbPath = "";
    private TvlrRow[] _allPrograms = Array.Empty<TvlrRow>();
    private CancellationTokenSource? _hakuViiveCancel;
    private bool _hasPendingSearchDebounce;
    private readonly object _searchCacheLock = new();
    private (SearchSnapshot Snapshot, List<TvlrRow> Rows)? _lastSearchCache;

    [ObservableProperty] private bool _onkoTietokantaLatautumassa = true;
    public bool IsLoadingState { get; private set; } = false;
    public event Action<TvlrRow>? PyydaSkrollaus;
    public event Action? KorostusMuuttui;

    [ObservableProperty] private string _ikkunaOtsikko = "TVLR-Selain 3";
    public ResettableRowCollection NaytettavatOhjelmat { get; } = new();
    [ObservableProperty] private TvlrRow? _valittuOhjelma;
    [ObservableProperty] private string _statusTeksti = "Ladataan tietokantaa muistiin...";

    private static readonly CompareInfo FiCompare = CultureInfo.GetCultureInfo("fi-FI").CompareInfo;

    // Sarakkeiden lajittelutila
    [ObservableProperty] private string _currentSort = "date";
    [ObservableProperty] private bool _sortDescending = false;

    // Tuloksista haku ja korostus (Ctrl+Alt+F)
    [ObservableProperty] private string _korostusHaku = "";
    [ObservableProperty] private bool _onkoKorostusPalkkiNakyvilla = false;
    [ObservableProperty] private string _korostusSijaintiTeksti = "";
    private readonly List<int> _highlightRowIndices = new();
    private int _currentHighlightIndex = -1;

    partial void OnValittuOhjelmaChanged(TvlrRow? value)
    {
        if (!IsLoadingState && value != null && !string.IsNullOrEmpty(value.DOCN) && AktiivinenValilehti != null)
        {
            AktiivinenValilehti.MuistettuDocn = value.DOCN;
            AktiivinenValilehti.MuistettuPaiva = value.Paiva;
        }
    }

    public ObservableCollection<Valilehti> Valilehdet { get; } = new();

    private Valilehti? _aktiivinenValilehti;
    public Valilehti? AktiivinenValilehti
    {
        get => _aktiivinenValilehti;
        set
        {
            if (_aktiivinenValilehti == value) return;

            if (_aktiivinenValilehti != null && value != null)
            {
                TallennaTila(_aktiivinenValilehti);
            }

            if (SetProperty(ref _aktiivinenValilehti, value))
            {
                if (value != null)
                {
                    LataaTila(value);
                }
            }
        }
    }

    public const int MaxValilehdet = 20;

    [RelayCommand]
    public void LisaaValilehti()
    {
        if (Valilehdet.Count >= MaxValilehdet) return;

        var uusi = new Valilehti();
        Valilehdet.Add(uusi);
        PaivitaValilehtienNumerot();
        AktiivinenValilehti = uusi;
    }

    [RelayCommand]
    public void SuljeValilehti(Valilehti? v)
    {
        if (v == null || Valilehdet.Count <= 1) return;

        int idx = Valilehdet.IndexOf(v);
        if (idx < 0) return;

        bool wasActive = (v == AktiivinenValilehti);

        if (wasActive)
        {
            int nextIdx = (idx == Valilehdet.Count - 1) ? idx - 1 : idx + 1;
            var nextTab = Valilehdet[nextIdx];

            // Vaihdetaan suoraan seuraavaan aktiiviseen välilehteen ilman poistuvan tilan tallennusta
            _aktiivinenValilehti = nextTab;
            OnPropertyChanged(nameof(AktiivinenValilehti));
            LataaTila(nextTab);
        }

        Valilehdet.Remove(v);
        PaivitaValilehtienNumerot();
    }

    public void ValitseValilehti(int indeksi)
    {
        if (indeksi >= 0 && indeksi < Valilehdet.Count)
        {
            AktiivinenValilehti = Valilehdet[indeksi];
        }
    }

    public void SeuraavaValilehti()
    {
        if (Valilehdet.Count <= 1 || AktiivinenValilehti == null) return;
        int curIdx = Valilehdet.IndexOf(AktiivinenValilehti);
        int nextIdx = (curIdx + 1) % Valilehdet.Count;
        ValitseValilehti(nextIdx);
    }

    public void EdellinenValilehti()
    {
        if (Valilehdet.Count <= 1 || AktiivinenValilehti == null) return;
        int curIdx = Valilehdet.IndexOf(AktiivinenValilehti);
        int prevIdx = (curIdx - 1 + Valilehdet.Count) % Valilehdet.Count;
        ValitseValilehti(prevIdx);
    }

    private static string MuotoileValilehtiOtsikko(Valilehti tab, int num)
    {
        string displayText;
        if (!string.IsNullOrWhiteSpace(tab.Haku))
        {
            displayText = tab.Haku.Trim();
        }
        else if (tab.HaePaivalla && tab.TarkkaPaiva.HasValue)
        {
            string ch = tab.ValitutKanavat.Count == 1 && tab.ValitutKanavat[0] != "Kaikki"
                ? $" {tab.ValitutKanavat[0]}"
                : "";
            displayText = $"{tab.TarkkaPaiva.Value:dd.MM.yyyy}{ch}";
        }
        else
        {
            displayText = $"Välilehti {num}";
        }

        if (displayText.Length > 20) displayText = displayText[..20] + "…";
        return $"{num}: {displayText}";
    }

    public void PaivitaValilehtienNumerot()
    {
        for (int i = 0; i < Valilehdet.Count; i++)
        {
            var tab = Valilehdet[i];
            tab.Otsikko = MuotoileValilehtiOtsikko(tab, i + 1);
        }
    }

    private void PaivitaAktiivisenOtsikko()
    {
        if (AktiivinenValilehti == null || IsLoadingState) return;
        AktiivinenValilehti.Haku = Haku;
        int idx = Valilehdet.IndexOf(AktiivinenValilehti);
        if (idx >= 0)
        {
            AktiivinenValilehti.Otsikko = MuotoileValilehtiOtsikko(AktiivinenValilehti, idx + 1);
        }
    }

    private void TallennaTila(Valilehti t)
    {
        t.Haku = Haku;
        t.HaeKuvauksesta = HaeKuvauksesta;
        t.VuosiArvo = VuosiArvo;
        t.HaeVuodella = HaeVuodella;
        t.Toimitus = Toimitus;
        t.ValitutKanavat = KanavatLista.Where(k => k.IsSelected).Select(k => k.Nimi).ToList();
        t.AlkuPvm = AlkuPvm;
        t.LoppuPvm = LoppuPvm;
        t.HaeValilla = HaeValilla;
        t.TarkkaPaiva = TarkkaPaiva;
        t.HaePaivalla = HaePaivalla;
        t.ViikonpaivaIndeksi = ViikonpaivaIndeksi;
        t.HaeViikonpaivalla = HaeViikonpaivalla;
        t.KelloAlkuText = KelloAlkuText;
        t.KelloLoppuText = KelloLoppuText;
        t.HaeKellonajalla = HaeKellonajalla;

        t.Lajittelu = CurrentSort;
        t.Laskeva = SortDescending;
        t.Korostus = KorostusHaku;

        if (ValittuOhjelma != null && !string.IsNullOrEmpty(ValittuOhjelma.DOCN))
        {
            t.MuistettuDocn = ValittuOhjelma.DOCN;
            t.MuistettuPaiva = ValittuOhjelma.Paiva;
        }

        if (NaytettavatOhjelmat.Count > 0 || !OnkoTietokantaLatautumassa)
        {
            t.TallennetutTulokset = NaytettavatOhjelmat.Items;
        }
    }

    private void LataaTila(Valilehti t)
    {
        IsLoadingState = true;

        Haku = t.Haku;
        HaeKuvauksesta = t.HaeKuvauksesta;
        VuosiArvo = t.VuosiArvo;
        HaeVuodella = t.HaeVuodella;
        Toimitus = t.Toimitus;

        _isUpdatingKanavat = true;
        foreach (var k in KanavatLista)
            k.IsSelected = t.ValitutKanavat.Contains(k.Nimi);
        PaivitaKanavaTeksti();
        _isUpdatingKanavat = false;

        AlkuPvm = t.AlkuPvm;
        LoppuPvm = t.LoppuPvm;
        HaeValilla = t.HaeValilla;
        TarkkaPaiva = t.TarkkaPaiva;
        HaePaivalla = t.HaePaivalla;
        ViikonpaivaIndeksi = t.ViikonpaivaIndeksi;
        HaeViikonpaivalla = t.HaeViikonpaivalla;
        KelloAlkuText = t.KelloAlkuText;
        KelloLoppuText = t.KelloLoppuText;
        HaeKellonajalla = t.HaeKellonajalla;

        CurrentSort = t.Lajittelu;
        SortDescending = t.Laskeva;
        KorostusHaku = t.Korostus;

        IsLoadingState = false;

        if (t.TallennetutTulokset != null && t.TallennetutTulokset.Count > 0)
        {
            NaytettavatOhjelmat.ReplaceWith(t.TallennetutTulokset);
            StatusTeksti = $"Näytetään {t.TallennetutTulokset.Count:N0} ohjelmaa.";
            
            if (!string.IsNullOrWhiteSpace(t.Korostus))
            {
                PaivitaKorostukset(t.TallennetutTulokset);
            }
            else
            {
                OnkoKorostusPalkkiNakyvilla = false;
                _highlightRowIndices.Clear();
                _currentHighlightIndex = -1;
                KorostusSijaintiTeksti = "";
            }

            TvlrRow? loydetty = EtsiRiviDocnTaiPaiva(t.TallennetutTulokset, t.MuistettuDocn, t.MuistettuPaiva);

            if (loydetty != null)
            {
                ValittuOhjelma = loydetty;
                PyydaSkrollaus?.Invoke(loydetty);
            }
            else
            {
                ValittuOhjelma = null;
            }
        }
        else
        {
            TeeSuodatusHeti(valitseValmisRiviDocn: t.MuistettuDocn);
        }

        PaivitaIkkunaOtsikko();
        IlmoitaLisaSuodattimetMuuttuneet();
    }

    private string _haku = "";
    public bool OnkoHakutekstia => _haku.Length > 0;
    public string Haku
    {
        get => _haku;
        set
        {
            if (SetProperty(ref _haku, value))
            {
                OnPropertyChanged(nameof(OnkoHakutekstia));
                if (!string.IsNullOrWhiteSpace(KorostusHaku))
                {
                    SuljeKorostusCore(ilmoitaUi: false);
                }
                PaivitaAktiivisenOtsikko();
                if (!IsLoadingState) PaivitaIkkunaOtsikko();

                if (!IsLoadingState)
                {
                    int debounce = (!string.IsNullOrEmpty(value) && _allPrograms.Length > 10_000) ? 70 : 0;
                    _hasPendingSearchDebounce = debounce > 0;
                    SuoritaHakuAsync(null, hyppaaAlkuun: false, debounceMs: debounce);
                }
            }
        }
    }

    public void VarmistaHakuValmis()
    {
        if (_hasPendingSearchDebounce && !IsLoadingState && !OnkoTietokantaLatautumassa)
        {
            _hasPendingSearchDebounce = false;
            TeeSuodatusHeti();
        }
    }

    private bool _haeKuvauksesta;
    [ObservableProperty] private bool _onkoKompaktiTila;
    public int AktiivisetLisaSuodattimetLkm => (Toimitus != "Kaikki" ? 1 : 0) + (HaeValilla ? 1 : 0) + (HaeViikonpaivalla ? 1 : 0) + (HaeKellonajalla ? 1 : 0);
    public bool OnkoAktiivisiaLisaSuodattimia => AktiivisetLisaSuodattimetLkm > 0;

    private void IlmoitaLisaSuodattimetMuuttuneet()
    {
        OnPropertyChanged(nameof(AktiivisetLisaSuodattimetLkm));
        OnPropertyChanged(nameof(OnkoAktiivisiaLisaSuodattimia));
    }

    public bool HaeKuvauksesta { get => _haeKuvauksesta; set { if (SetProperty(ref _haeKuvauksesta, value) && !string.IsNullOrWhiteSpace(_haku)) TeeSuodatusHeti(); } }

    private bool _haeVuodella;
    public bool HaeVuodella { get => _haeVuodella; set { if (SetProperty(ref _haeVuodella, value)) { if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }

    private decimal _vuosiArvo = 1996;
    public decimal VuosiArvo { get => _vuosiArvo; set { if (SetProperty(ref _vuosiArvo, value) && _haeVuodella) { if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }

    [ObservableProperty] private List<string> _toimitukset = new() { "Kaikki" };
    private string _toimitus = "Kaikki";
    public string Toimitus { get => _toimitus; set { if (SetProperty(ref _toimitus, value)) { IlmoitaLisaSuodattimetMuuttuneet(); if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }

    public ObservableCollection<KanavaValinta> KanavatLista { get; } = new();
    [ObservableProperty] private string _valitutKanavatTeksti = "Kaikki";
    private bool _isUpdatingKanavat = false;

    private bool _haeValilla;
    public bool HaeValilla { get => _haeValilla; set { if (SetProperty(ref _haeValilla, value)) { IlmoitaLisaSuodattimetMuuttuneet(); if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }
    private DateTime? _alkuPvm = new DateTime(1985, 1, 1);
    public DateTime? AlkuPvm { get => _alkuPvm; set { if (SetProperty(ref _alkuPvm, value) && _haeValilla) { if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }
    private DateTime? _loppuPvm = new DateTime(2007, 12, 31);
    public DateTime? LoppuPvm { get => _loppuPvm; set { if (SetProperty(ref _loppuPvm, value) && _haeValilla) { if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }

    private bool _haePaivalla;
    public bool HaePaivalla { get => _haePaivalla; set { if (SetProperty(ref _haePaivalla, value)) { if (!IsLoadingState) { if (AktiivinenValilehti != null) AktiivinenValilehti.HaePaivalla = value; PaivitaAktiivisenOtsikko(); PaivitaIkkunaOtsikko(); } TeeSuodatusHeti(); } } }
    private DateTime? _tarkkaPaiva = new DateTime(1996, 12, 31);
    public DateTime? TarkkaPaiva { get => _tarkkaPaiva; set { if (SetProperty(ref _tarkkaPaiva, value) && _haePaivalla) { if (!IsLoadingState) { if (AktiivinenValilehti != null) AktiivinenValilehti.TarkkaPaiva = value; PaivitaAktiivisenOtsikko(); PaivitaIkkunaOtsikko(); } TeeSuodatusHeti(); } } }

    [RelayCommand]
    public void SeuraavaPaiva()
    {
        DateTime cur = TarkkaPaiva ?? new DateTime(1996, 12, 31);
        if (cur.Date < DateTime.MaxValue.Date)
        {
            TarkkaPaiva = cur.Date.AddDays(1);
        }
    }

    [RelayCommand]
    public void EdellinenPaiva()
    {
        DateTime cur = TarkkaPaiva ?? new DateTime(1996, 12, 31);
        if (cur.Date > DateTime.MinValue.Date)
        {
            TarkkaPaiva = cur.Date.AddDays(-1);
        }
    }

    private bool _haeViikonpaivalla;
    public bool HaeViikonpaivalla { get => _haeViikonpaivalla; set { if (SetProperty(ref _haeViikonpaivalla, value)) { IlmoitaLisaSuodattimetMuuttuneet(); if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }
    private int _viikonpaivaIndeksi = 0;
    public int ViikonpaivaIndeksi { get => _viikonpaivaIndeksi; set { if (SetProperty(ref _viikonpaivaIndeksi, value) && _haeViikonpaivalla) { if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }

    private bool _haeKellonajalla;
    public bool HaeKellonajalla { get => _haeKellonajalla; set { if (SetProperty(ref _haeKellonajalla, value)) { IlmoitaLisaSuodattimetMuuttuneet(); if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }
    private string _kelloAlkuText = "0:00";
    public string KelloAlkuText { get => _kelloAlkuText; set { if (SetProperty(ref _kelloAlkuText, value) && _haeKellonajalla) { if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }
    private string _kelloLoppuText = "23:59";
    public string KelloLoppuText { get => _kelloLoppuText; set { if (SetProperty(ref _kelloLoppuText, value) && _haeKellonajalla) { if (!IsLoadingState) PaivitaIkkunaOtsikko(); TeeSuodatusHeti(); } } }
    
    // HAKUTULOSTEN SKAALAUS
    [ObservableProperty] private double _hakutuloksetFonttikoko = SovellusAsetukset.Instance.HakutuloksetFonttikoko;
    public double HakutuloksetRivikorkeus => Math.Max(22, HakutuloksetFonttikoko + 13.0);

    partial void OnHakutuloksetFonttikokoChanged(double value)
    {
        if (Math.Abs(SovellusAsetukset.Instance.HakutuloksetFonttikoko - value) > 0.01)
            SovellusAsetukset.Instance.HakutuloksetFonttikoko = value;
        OnPropertyChanged(nameof(HakutuloksetRivikorkeus));
    }

    public void SuurennaFonttikokoa()
    {
        if (HakutuloksetFonttikoko < 22.0)
            HakutuloksetFonttikoko += 1.0;
    }

    public void PienennaFonttikokoa()
    {
        if (HakutuloksetFonttikoko > 10.0)
            HakutuloksetFonttikoko -= 1.0;
    }

    public MainWindowViewModel()
    {
        SovellusAsetukset.Instance.PropertyChanged += (_, ev) =>
        {
            if (ev.PropertyName == nameof(SovellusAsetukset.HakutuloksetFonttikoko) &&
                Math.Abs(HakutuloksetFonttikoko - SovellusAsetukset.Instance.HakutuloksetFonttikoko) > 0.01)
            {
                HakutuloksetFonttikoko = SovellusAsetukset.Instance.HakutuloksetFonttikoko;
            }
        };

        string[] kanavat = { "Kaikki", "YLE TV1", "YLE TV2", "MTV1", "MTV2", "Kolmoskanava", "MTV3", "Nelonen", "TVTV!", "Subtv", "Yle Fem", "Yle Teema", "Yle Extra", "YLE24", "TV Finland", "MTV3+", "Urheilukanava", "MTV3 Max", "MTV3 Leffa", "Subtv Juniori" };
        foreach (var k in kanavat) KanavatLista.Add(new KanavaValinta(k, OnKanavaSelectionChanged));

        _isUpdatingKanavat = true;
        KanavatLista[0].IsSelected = true;
        _isUpdatingKanavat = false;

        LataaIstuntoTaiOletus();
        _ = Task.Run(LataaTietokantaTaustallaAsync);
    }

    private static readonly string IstuntoTiedosto = Path.Combine(AppContext.BaseDirectory, "istunto.json");
    private static readonly JsonSerializerOptions IstuntoJsonOptions = new() { WriteIndented = true };

    public void TallennaIstunto()
    {
        try
        {
            if (!SovellusAsetukset.Instance.TallennaValilehdet)
            {
                if (File.Exists(IstuntoTiedosto)) File.Delete(IstuntoTiedosto);
                return;
            }

            if (AktiivinenValilehti != null)
            {
                TallennaTila(AktiivinenValilehti);
            }

            var dto = new IstuntoTila
            {
                AktiivinenIndeksi = AktiivinenValilehti != null ? Math.Max(0, Valilehdet.IndexOf(AktiivinenValilehti)) : 0
            };

            foreach (var tab in Valilehdet)
            {
                dto.Valilehdet.Add(new ValilehtiTila
                {
                    Haku = tab.Haku,
                    HaeKuvauksesta = tab.HaeKuvauksesta,
                    VuosiArvo = tab.VuosiArvo,
                    HaeVuodella = tab.HaeVuodella,
                    Toimitus = string.IsNullOrWhiteSpace(tab.Toimitus) ? "Kaikki" : tab.Toimitus,
                    ValitutKanavat = tab.ValitutKanavat.Count > 0 ? new List<string>(tab.ValitutKanavat) : new List<string> { "Kaikki" },
                    AlkuPvm = tab.AlkuPvm,
                    LoppuPvm = tab.LoppuPvm,
                    HaeValilla = tab.HaeValilla,
                    TarkkaPaiva = tab.TarkkaPaiva,
                    HaePaivalla = tab.HaePaivalla,
                    ViikonpaivaIndeksi = tab.ViikonpaivaIndeksi,
                    HaeViikonpaivalla = tab.HaeViikonpaivalla,
                    KelloAlkuText = tab.KelloAlkuText,
                    KelloLoppuText = tab.KelloLoppuText,
                    HaeKellonajalla = tab.HaeKellonajalla,
                    Lajittelu = string.IsNullOrEmpty(tab.Lajittelu) ? "date" : tab.Lajittelu,
                    Laskeva = tab.Laskeva,
                    Korostus = tab.Korostus,
                    MuistettuDocn = tab.MuistettuDocn,
                    MuistettuPaiva = tab.MuistettuPaiva
                });
            }

            string json = JsonSerializer.Serialize(dto, IstuntoJsonOptions);
            File.WriteAllText(IstuntoTiedosto, json, Encoding.UTF8);
        }
        catch { }
    }

    private void LataaIstuntoTaiOletus()
    {
        if (SovellusAsetukset.Instance.TallennaValilehdet && File.Exists(IstuntoTiedosto))
        {
            try
            {
                string json = File.ReadAllText(IstuntoTiedosto, Encoding.UTF8);
                var dto = JsonSerializer.Deserialize<IstuntoTila>(json);
                if (dto != null && dto.Valilehdet.Count > 0)
                {
                    var initialToimitukset = new List<string> { "Kaikki" };
                    foreach (var s in dto.Valilehdet.Take(MaxValilehdet))
                    {
                        string toim = string.IsNullOrWhiteSpace(s.Toimitus) ? "Kaikki" : s.Toimitus;
                        if (!initialToimitukset.Contains(toim)) initialToimitukset.Add(toim);

                        Valilehdet.Add(new Valilehti
                        {
                            Haku = s.Haku ?? "",
                            HaeKuvauksesta = s.HaeKuvauksesta,
                            VuosiArvo = s.VuosiArvo is >= 1900 and <= 2100 ? s.VuosiArvo : 1996,
                            HaeVuodella = s.HaeVuodella,
                            Toimitus = toim,
                            ValitutKanavat = s.ValitutKanavat is { Count: > 0 } ? s.ValitutKanavat : new List<string> { "Kaikki" },
                            AlkuPvm = s.AlkuPvm ?? new DateTime(1985, 1, 1),
                            LoppuPvm = s.LoppuPvm ?? new DateTime(2007, 12, 31),
                            HaeValilla = s.HaeValilla,
                            TarkkaPaiva = s.TarkkaPaiva ?? new DateTime(1996, 12, 31),
                            HaePaivalla = s.HaePaivalla,
                            ViikonpaivaIndeksi = Math.Clamp(s.ViikonpaivaIndeksi, 0, 6),
                            HaeViikonpaivalla = s.HaeViikonpaivalla,
                            KelloAlkuText = string.IsNullOrWhiteSpace(s.KelloAlkuText) ? "0:00" : s.KelloAlkuText,
                            KelloLoppuText = string.IsNullOrWhiteSpace(s.KelloLoppuText) ? "23:59" : s.KelloLoppuText,
                            HaeKellonajalla = s.HaeKellonajalla,
                            Lajittelu = string.IsNullOrEmpty(s.Lajittelu) ? "date" : s.Lajittelu,
                            Laskeva = s.Laskeva,
                            Korostus = s.Korostus ?? "",
                            MuistettuDocn = s.MuistettuDocn ?? "",
                            MuistettuPaiva = s.MuistettuPaiva
                        });
                    }

                    Toimitukset = initialToimitukset;
                    PaivitaValilehtienNumerot();
                    int idx = Math.Clamp(dto.AktiivinenIndeksi, 0, Valilehdet.Count - 1);
                    AktiivinenValilehti = Valilehdet[idx];
                    return;
                }
            }
            catch { }
        }

        LisaaValilehti();
    }
    
    // LAJITTELU
    public void LajitteleSarakkeenMukaan(string sarakeAvain)
    {
        if (string.Equals(CurrentSort, sarakeAvain, StringComparison.Ordinal))
        {
            SortDescending = !SortDescending;
        }
        else
        {
            CurrentSort = sarakeAvain;
            SortDescending = false;
        }

        TeeSuodatusHeti(hyppaaAlkuun: true);
    }

    public bool AvaaKanavaJaPaivaUudellaValilehdella(string verkkoNimi, DateTime paiva, string docn)
    {
        if (Valilehdet.Count >= MaxValilehdet)
        {
            StatusTeksti = $"Maksimimäärä välilehtiä ({MaxValilehdet}) on jo auki.";
            return false;
        }

        LisaaValilehti();
        AsetaKanavaJaPaiva(verkkoNimi, paiva, docn);
        return true;
    }

    public void AsetaKanavaJaPaiva(string verkkoNimi, DateTime paiva, string docn)
    {
        IsLoadingState = true;
        Haku = "";

        string targetKanava = string.Equals(verkkoNimi, "Subtv Leffa", StringComparison.OrdinalIgnoreCase) ? "MTV3 Leffa" : verkkoNimi;

        _isUpdatingKanavat = true;
        bool anySelected = false;
        foreach (var k in KanavatLista)
        {
            bool match = string.Equals(k.Nimi, targetKanava, StringComparison.OrdinalIgnoreCase);
            k.IsSelected = match;
            if (match) anySelected = true;
        }
        if (!anySelected)
        {
            var kaikki = KanavatLista.FirstOrDefault(k => k.Nimi == "Kaikki");
            if (kaikki != null) kaikki.IsSelected = true;
        }
        PaivitaKanavaTeksti();
        _isUpdatingKanavat = false;

        HaeValilla = false;
        HaePaivalla = true;
        TarkkaPaiva = paiva.Date;

        if (AktiivinenValilehti != null)
        {
            AktiivinenValilehti.Haku = "";
            AktiivinenValilehti.HaeValilla = false;
            AktiivinenValilehti.HaePaivalla = true;
            AktiivinenValilehti.TarkkaPaiva = paiva.Date;
            AktiivinenValilehti.ValitutKanavat = KanavatLista.Where(k => k.IsSelected).Select(k => k.Nimi).ToList();
            AktiivinenValilehti.MuistettuDocn = docn;
            AktiivinenValilehti.MuistettuPaiva = paiva;
            PaivitaValilehtienNumerot();
        }

        IsLoadingState = false;
        TeeSuodatusHeti(valitseValmisRiviDocn: docn);
        PaivitaIkkunaOtsikko();
        IlmoitaLisaSuodattimetMuuttuneet();
    }
    
    // KOROSTUSHAKU (Ctrl+Alt+F)
    public void AsetaKorostusHaku(string text)
    {
        KorostusHaku = text?.Trim() ?? "";
        if (AktiivinenValilehti != null) AktiivinenValilehti.Korostus = KorostusHaku;

        var list = NaytettavatOhjelmat.Items;
        PaivitaKorostukset(list);
        KorostusMuuttui?.Invoke();
        if (_highlightRowIndices.Count > 0)
        {
            SiirryKorostukseen();
        }
    }

    private void PaivitaKorostukset(List<TvlrRow>? list)
    {
        if (list == null) return;

        bool hasKorostus = !string.IsNullOrWhiteSpace(KorostusHaku);

        if (!hasKorostus)
        {
            if (_highlightRowIndices.Count > 0)
            {
                foreach (int idx in _highlightRowIndices)
                {
                    if (idx >= 0 && idx < list.Count)
                    {
                        list[idx].OnkoKorostettu = false;
                    }
                }
                _highlightRowIndices.Clear();
            }
            OnkoKorostusPalkkiNakyvilla = false;
            _currentHighlightIndex = -1;
            KorostusSijaintiTeksti = "";
            return;
        }

        _highlightRowIndices.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            var row = list[i];
            bool match = row.Nimi.Contains(KorostusHaku, StringComparison.OrdinalIgnoreCase);
            row.OnkoKorostettu = match;
            if (match)
            {
                _highlightRowIndices.Add(i);
            }
        }

        OnkoKorostusPalkkiNakyvilla = _highlightRowIndices.Count > 0;
        if (_highlightRowIndices.Count == 0)
        {
            _currentHighlightIndex = -1;
            KorostusSijaintiTeksti = "";
        }
        else
        {
            _currentHighlightIndex = 0;
            KorostusSijaintiTeksti = $"1 / {_highlightRowIndices.Count}";
        }
    }

    [RelayCommand]
    public void SeuraavaKorostus()
    {
        if (_highlightRowIndices.Count == 0) return;
        _currentHighlightIndex++;
        if (_currentHighlightIndex >= _highlightRowIndices.Count) _currentHighlightIndex = 0;
        SiirryKorostukseen();
    }

    [RelayCommand]
    public void EdellinenKorostus()
    {
        if (_highlightRowIndices.Count == 0) return;
        _currentHighlightIndex--;
        if (_currentHighlightIndex < 0) _currentHighlightIndex = _highlightRowIndices.Count - 1;
        SiirryKorostukseen();
    }

    private void SiirryKorostukseen()
    {
        var list = NaytettavatOhjelmat.Items;
        if (_currentHighlightIndex >= 0 && _currentHighlightIndex < _highlightRowIndices.Count)
        {
            int rowIdx = _highlightRowIndices[_currentHighlightIndex];
            if (rowIdx >= 0 && rowIdx < list.Count)
            {
                var row = list[rowIdx];
                ValittuOhjelma = row;
                PyydaSkrollaus?.Invoke(row);
                KorostusSijaintiTeksti = $"{_currentHighlightIndex + 1} / {_highlightRowIndices.Count}";
            }
        }
    }

    [RelayCommand]
    public void SuljeKorostus() => SuljeKorostusCore(ilmoitaUi: true);

    private void SuljeKorostusCore(bool ilmoitaUi)
    {
        KorostusHaku = "";
        if (AktiivinenValilehti != null) AktiivinenValilehti.Korostus = "";
        var list = NaytettavatOhjelmat.Items;
        if (list.Count > 0 || !OnkoTietokantaLatautumassa)
        {
            PaivitaKorostukset(list);
            if (ilmoitaUi)
            {
                KorostusMuuttui?.Invoke();
            }
        }
        else
        {
            OnkoKorostusPalkkiNakyvilla = false;
            _highlightRowIndices.Clear();
            _currentHighlightIndex = -1;
            KorostusSijaintiTeksti = "";
        }
    }

    [RelayCommand]
    public void Tyhjenna()
    {
        string? keepDocn = ValittuOhjelma?.DOCN ?? AktiivinenValilehti?.MuistettuDocn;
        DateTime? keepDate = ValittuOhjelma?.Paiva ?? AktiivinenValilehti?.MuistettuPaiva;

        IsLoadingState = true;
        Haku = "";
        HaeKuvauksesta = false;
        HaeVuodella = false;
        VuosiArvo = 1996;
        Toimitus = "Kaikki";

        _isUpdatingKanavat = true;
        for (int i = 0; i < KanavatLista.Count; i++)
        {
            KanavatLista[i].IsSelected = (i == 0);
        }
        PaivitaKanavaTeksti();
        _isUpdatingKanavat = false;

        HaeValilla = false;
        AlkuPvm = new DateTime(1985, 1, 1);
        LoppuPvm = new DateTime(2007, 12, 31);
        HaePaivalla = false;
        TarkkaPaiva = new DateTime(1996, 12, 31);
        HaeViikonpaivalla = false;
        ViikonpaivaIndeksi = 0;
        HaeKellonajalla = false;
        KelloAlkuText = "0:00";
        KelloLoppuText = "23:59";

        CurrentSort = "date";
        SortDescending = false;

        SuljeKorostusCore(ilmoitaUi: false);

        if (AktiivinenValilehti != null)
        {
            TallennaTila(AktiivinenValilehti);
            AktiivinenValilehti.MuistettuDocn = keepDocn ?? "";
            AktiivinenValilehti.MuistettuPaiva = keepDate;
        }

        IsLoadingState = false;
        PaivitaAktiivisenOtsikko();
        TeeSuodatusHeti(valitseValmisRiviDocn: keepDocn);
        PaivitaIkkunaOtsikko();
        IlmoitaLisaSuodattimetMuuttuneet();
    }

    private void OnKanavaSelectionChanged(KanavaValinta muuttunut)
    {
        if (_isUpdatingKanavat) return;
        _isUpdatingKanavat = true;

        if (muuttunut.Nimi == "Kaikki" && muuttunut.IsSelected)
        {
            foreach (var k in KanavatLista.Where(k => k.Nimi != "Kaikki")) k.IsSelected = false;
        }
        else if (muuttunut.Nimi != "Kaikki" && muuttunut.IsSelected)
        {
            var kaikki = KanavatLista.FirstOrDefault(k => k.Nimi == "Kaikki");
            if (kaikki != null) kaikki.IsSelected = false;
        }
        else if (!muuttunut.IsSelected)
        {
            if (!KanavatLista.Any(k => k.IsSelected))
            {
                var kaikki = KanavatLista.FirstOrDefault(k => k.Nimi == "Kaikki");
                if (kaikki != null) kaikki.IsSelected = true;
            }
        }

        PaivitaKanavaTeksti();
        _isUpdatingKanavat = false;
        if (!IsLoadingState)
        {
            if (AktiivinenValilehti != null)
            {
                AktiivinenValilehti.ValitutKanavat = KanavatLista.Where(k => k.IsSelected).Select(k => k.Nimi).ToList();
                PaivitaAktiivisenOtsikko();
            }
            PaivitaIkkunaOtsikko();
        }
        TeeSuodatusHeti();
    }

    private void PaivitaKanavaTeksti()
    {
        int selectedCount = 0;
        string? first = null;
        string? second = null;
        for (int i = 0; i < KanavatLista.Count; i++)
        {
            var k = KanavatLista[i];
            if (!k.IsSelected) continue;
            if (k.Nimi == "Kaikki")
            {
                ValitutKanavatTeksti = "Kaikki";
                return;
            }
            if (selectedCount == 0) first = k.Nimi;
            else if (selectedCount == 1) second = k.Nimi;
            selectedCount++;
        }

        if (selectedCount == 0) ValitutKanavatTeksti = "Kaikki";
        else if (selectedCount == 1) ValitutKanavatTeksti = first!;
        else if (selectedCount == 2) ValitutKanavatTeksti = $"{first}, {second}";
        else ValitutKanavatTeksti = $"{selectedCount} kanavaa valittu";
    }

    public void PaivitaIkkunaOtsikko()
    {
        const string appName = "TVLR-Selain 3";
        var parts = new List<string>(6);

        if (!string.IsNullOrWhiteSpace(Haku))
            parts.Add(Haku.Trim());

        if (HaePaivalla && TarkkaPaiva.HasValue)
            parts.Add(TarkkaPaiva.Value.ToString("dd.MM.yyyy"));
        else if (HaeValilla && AlkuPvm.HasValue && LoppuPvm.HasValue)
            parts.Add($"{AlkuPvm.Value:dd.MM.yyyy}–{LoppuPvm.Value:dd.MM.yyyy}");

        if (HaeViikonpaivalla)
        {
            string[] vkopvNimet = { "maanantai", "tiistai", "keskiviikko", "torstai", "perjantai", "lauantai", "sunnuntai" };
            if (ViikonpaivaIndeksi >= 0 && ViikonpaivaIndeksi < vkopvNimet.Length)
                parts.Add(vkopvNimet[ViikonpaivaIndeksi]);
        }

        if (HaeVuodella)
            parts.Add(((int)VuosiArvo).ToString());

        if (HaeKellonajalla)
        {
            string a = KelloAlkuText.Trim();
            string b = KelloLoppuText.Trim();
            if (!string.IsNullOrWhiteSpace(a) || !string.IsNullOrWhiteSpace(b))
                parts.Add($"{a}–{b}");
        }

        if (ValitutKanavatTeksti != "Kaikki")
        {
            List<string>? chNames = null;
            for (int i = 0; i < KanavatLista.Count; i++)
            {
                var k = KanavatLista[i];
                if (k.IsSelected && k.Nimi != "Kaikki")
                {
                    chNames ??= new List<string>(4);
                    chNames.Add(k.Nimi);
                }
            }
            if (chNames != null && chNames.Count > 0)
                parts.Add(string.Join(", ", chNames));
        }

        if (Toimitus != "Kaikki" && !string.IsNullOrWhiteSpace(Toimitus))
            parts.Add(Toimitus);

        IkkunaOtsikko = parts.Count > 0
            ? $"{string.Join(" - ", parts)} - {appName}"
            : appName;
    }

    private record SearchSnapshot(
        string NormalizedSearch,
        string RawSearch,
        bool HasSearch,
        bool SearchDesc,
        bool FilterYear,
        int TargetYear,
        string TargetToimitus,
        bool FilterToimitus,
        HashSet<string> SelectedChannels,
        string? SingleChannel,
        bool FilterChannels,
        bool FilterWeekday,
        int TargetDay,
        bool HasValidTime,
        TimeSpan AlkuKello,
        TimeSpan LoppuKello,
        bool FilterSingleDate,
        DateTime SingleDate,
        bool FilterRangeDate,
        DateTime RangeStart,
        DateTime RangeEnd,
        string SortType,
        bool SortDescending,
        string Korostus
    );

    private long _hakuSeq = 0;

    private void TeeSuodatusHeti(string? valitseValmisRiviDocn = null, bool hyppaaAlkuun = false)
    {
        if (IsLoadingState) return;
        _hasPendingSearchDebounce = false;
        if (!hyppaaAlkuun)
        {
            valitseValmisRiviDocn ??= ValittuOhjelma?.DOCN ?? AktiivinenValilehti?.MuistettuDocn;
        }
        SuoritaHakuAsync(valitseValmisRiviDocn, hyppaaAlkuun, debounceMs: 0);
    }

    private async void SuoritaHakuAsync(string? valitseValmisRiviDocn, bool hyppaaAlkuun = false, int debounceMs = 0)
    {
        if (OnkoTietokantaLatautumassa) return;

        string? targetDocn = hyppaaAlkuun ? null : (valitseValmisRiviDocn ?? ValittuOhjelma?.DOCN ?? AktiivinenValilehti?.MuistettuDocn);
        DateTime? targetDate = hyppaaAlkuun ? null : (ValittuOhjelma?.Paiva ?? AktiivinenValilehti?.MuistettuPaiva);

        long mySeq = Interlocked.Increment(ref _hakuSeq);
        var oldCts = _hakuViiveCancel;
        var newCts = new CancellationTokenSource();
        _hakuViiveCancel = newCts;
        oldCts?.Cancel();
        oldCts?.Dispose();
        var token = newCts.Token;

        try
        {
            if (debounceMs > 0)
            {
                await Task.Delay(debounceMs, token);
                if (token.IsCancellationRequested || mySeq != Volatile.Read(ref _hakuSeq)) return;
            }
            _hasPendingSearchDebounce = false;

            var snapshot = OtaTilannevedos();
            var tulokset = await Task.Run(() => SuoritaSuodatusTaustalla(snapshot, token), token);

            if (token.IsCancellationRequested || mySeq != Volatile.Read(ref _hakuSeq)) return;

            NaytettavatOhjelmat.ReplaceWith(tulokset);
            StatusTeksti = $"Näytetään {tulokset.Count:N0} ohjelmaa.";
            PaivitaKorostukset(tulokset);

            if (AktiivinenValilehti != null)
            {
                AktiivinenValilehti.TallennetutTulokset = tulokset;
            }

            TvlrRow? valittava = EtsiRiviDocnTaiPaiva(tulokset, targetDocn, targetDate);

            if (valittava != null)
            {
                ValittuOhjelma = valittava;
                if (AktiivinenValilehti != null)
                {
                    AktiivinenValilehti.MuistettuDocn = valittava.DOCN;
                    AktiivinenValilehti.MuistettuPaiva = valittava.Paiva;
                }
                PyydaSkrollaus?.Invoke(valittava);
            }
        }
        catch (OperationCanceledException) { }
    }

    [GeneratedRegex(@"(?i)\byear:(\d{4})\b")]
    private static partial Regex InlineYearRegex();

    private SearchSnapshot OtaTilannevedos()
    {
        string rawSearch = Haku?.Trim() ?? "";
        int? inlineYear = null;
        string textWithoutYear = rawSearch;
        if (rawSearch.Length >= 9 && rawSearch.Contains("year:", StringComparison.OrdinalIgnoreCase))
        {
            var yearMatch = InlineYearRegex().Match(rawSearch);
            if (yearMatch.Success)
            {
                if (int.TryParse(yearMatch.Groups[1].ValueSpan, out int yVal))
                    inlineYear = yVal;
                textWithoutYear = rawSearch.Remove(yearMatch.Index, yearMatch.Length).Trim();
            }
        }

        string normalizedSearch = !string.IsNullOrWhiteSpace(textWithoutYear) ? NormalizeSearch(textWithoutYear) : "";

        bool filterYear = HaeVuodella || inlineYear.HasValue;
        int targetYear = HaeVuodella ? (int)VuosiArvo : (inlineYear ?? 1996);

        var channels = new HashSet<string>(StringComparer.Ordinal);
        bool hasKaikki = false;
        for (int i = 0; i < KanavatLista.Count; i++)
        {
            var k = KanavatLista[i];
            if (!k.IsSelected) continue;
            if (k.Nimi == "Kaikki") { hasKaikki = true; break; }
            channels.Add(k.Nimi);
        }
        if (!hasKaikki && channels.Contains("MTV3 Leffa"))
        {
            channels.Add("Subtv Leffa");
        }
        bool filterChannels = !hasKaikki && channels.Count > 0;
        string? singleChannel = filterChannels && channels.Count == 1 ? channels.First() : null;

        int[] dayMap = { 1, 2, 3, 4, 5, 6, 0 };
        int targetDay = HaeViikonpaivalla && ViikonpaivaIndeksi >= 0 && ViikonpaivaIndeksi < dayMap.Length ? dayMap[ViikonpaivaIndeksi] : -1;

        TimeSpan? alkuKello = HaeKellonajalla ? ParseTime(KelloAlkuText) : null;
        TimeSpan? loppuKello = HaeKellonajalla ? ParseTime(KelloLoppuText) : null;
        bool hasValidTime = HaeKellonajalla && alkuKello.HasValue && loppuKello.HasValue;

        bool filterSingleDate = HaePaivalla && TarkkaPaiva.HasValue;
        DateTime singleDate = filterSingleDate ? TarkkaPaiva!.Value.Date : DateTime.MinValue;

        bool filterRangeDate = !filterSingleDate && HaeValilla && AlkuPvm.HasValue && LoppuPvm.HasValue;
        DateTime rangeStart = filterRangeDate ? AlkuPvm!.Value.Date : DateTime.MinValue;
        DateTime rangeEnd = filterRangeDate ? LoppuPvm!.Value.Date : DateTime.MinValue;

        return new SearchSnapshot(
            normalizedSearch,
            textWithoutYear,
            !string.IsNullOrEmpty(normalizedSearch),
            HaeKuvauksesta,
            filterYear,
            targetYear,
            (Toimitus != "Kaikki" && !string.IsNullOrWhiteSpace(Toimitus)) ? Toimitus : "",
            (Toimitus != "Kaikki" && !string.IsNullOrWhiteSpace(Toimitus)),
            channels,
            singleChannel,
            filterChannels,
            HaeViikonpaivalla,
            targetDay,
            hasValidTime,
            alkuKello ?? TimeSpan.Zero,
            loppuKello ?? TimeSpan.Zero,
            filterSingleDate,
            singleDate,
            filterRangeDate,
            rangeStart,
            rangeEnd,
            CurrentSort,
            SortDescending,
            KorostusHaku
        );
    }

    private static TvlrRow? EtsiRiviDocnTaiPaiva(List<TvlrRow> rows, string? targetDocn, DateTime? targetDate)
    {
        if (rows.Count == 0) return null;

        if (!string.IsNullOrEmpty(targetDocn))
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (string.Equals(rows[i].DOCN, targetDocn, StringComparison.Ordinal))
                    return rows[i];
            }
        }

        if (targetDate.HasValue)
        {
            return EtsiLahinPaivaRivi(rows, targetDate.Value);
        }

        return rows[0];
    }

    private static TvlrRow EtsiLahinPaivaRivi(List<TvlrRow> rows, DateTime targetDate)
    {
        TvlrRow best = rows[0];
        long targetTicks = targetDate.Ticks;
        long bestDiff = Math.Abs(best.Paiva.Ticks - targetTicks);
        if (bestDiff == 0) return best;

        for (int i = 1; i < rows.Count; i++)
        {
            long diff = Math.Abs(rows[i].Paiva.Ticks - targetTicks);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                best = rows[i];
                if (bestDiff == 0) break;
            }
        }
        return best;
    }

    private static int EtsiPvmAlaraja(TvlrRow[] items, DateTime targetDate)
    {
        int lo = 0, hi = items.Length;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (items[mid].Paiva < targetDate) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    private static int EtsiPvmYlaraja(TvlrRow[] items, int startLo, DateTime targetDate)
    {
        int lo = startLo, hi = items.Length;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (items[mid].Paiva <= targetDate) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    private static bool SamanSuodattimenPohja(SearchSnapshot prev, SearchSnapshot next)
    {
        return prev.FilterYear == next.FilterYear &&
               (!prev.FilterYear || prev.TargetYear == next.TargetYear) &&
               prev.FilterToimitus == next.FilterToimitus &&
               (!prev.FilterToimitus || string.Equals(prev.TargetToimitus, next.TargetToimitus, StringComparison.Ordinal)) &&
               prev.FilterWeekday == next.FilterWeekday &&
               (!prev.FilterWeekday || prev.TargetDay == next.TargetDay) &&
               prev.HasValidTime == next.HasValidTime &&
               (!prev.HasValidTime || (prev.AlkuKello == next.AlkuKello && prev.LoppuKello == next.LoppuKello)) &&
               prev.FilterSingleDate == next.FilterSingleDate &&
               (!prev.FilterSingleDate || prev.SingleDate == next.SingleDate) &&
               prev.FilterRangeDate == next.FilterRangeDate &&
               (!prev.FilterRangeDate || (prev.RangeStart == next.RangeStart && prev.RangeEnd == next.RangeEnd)) &&
               prev.FilterChannels == next.FilterChannels &&
               (!prev.FilterChannels || (
                   prev.SingleChannel != null && next.SingleChannel != null
                       ? string.Equals(prev.SingleChannel, next.SingleChannel, StringComparison.Ordinal)
                       : prev.SelectedChannels.SetEquals(next.SelectedChannels)));
    }

    private List<TvlrRow> SuoritaSuodatusTaustalla(SearchSnapshot s, CancellationToken token)
    {
        if (_allPrograms.Length == 0) return new List<TvlrRow>(0);

        List<TvlrRow>? baseSubset = null;
        SearchSnapshot? baseSnap = null;
        lock (_searchCacheLock)
        {
            if (_lastSearchCache is { } cached &&
                !s.SearchDesc && !cached.Snapshot.SearchDesc &&
                SamanSuodattimenPohja(cached.Snapshot, s) &&
                (!cached.Snapshot.HasSearch ||
                 (s.HasSearch && s.NormalizedSearch.Contains(cached.Snapshot.NormalizedSearch, StringComparison.Ordinal))))
            {
                baseSnap = cached.Snapshot;
                baseSubset = cached.Rows;
            }
        }

        bool alreadySorted = false;
        List<TvlrRow> finalRows;

        if (baseSubset != null && baseSnap != null)
        {
            bool sameSort = string.Equals(baseSnap.SortType, s.SortType, StringComparison.Ordinal) &&
                            baseSnap.SortDescending == s.SortDescending;

            if (baseSnap.HasSearch == s.HasSearch &&
                (!s.HasSearch || string.Equals(baseSnap.NormalizedSearch, s.NormalizedSearch, StringComparison.Ordinal)))
            {
                finalRows = new List<TvlrRow>(baseSubset);
                alreadySorted = sameSort;
            }
            else if (baseSubset.Count < 8192)
            {
                finalRows = new List<TvlrRow>(Math.Min(512, baseSubset.Count));
                string needle = s.NormalizedSearch;
                for (int i = 0; i < baseSubset.Count; i++)
                {
                    if ((i & 1023) == 0 && token.IsCancellationRequested) return new List<TvlrRow>(0);
                    var x = baseSubset[i];
                    if (x.NimiNormalized.Contains(needle, StringComparison.Ordinal))
                        finalRows.Add(x);
                }
                alreadySorted = sameSort;
            }
            else
            {
                finalRows = SuodataRinnakkainLista(
                    baseSubset,
                    s.NormalizedSearch,
                    token);
                if (token.IsCancellationRequested) return new List<TvlrRow>(0);
                alreadySorted = sameSort;
            }
        }
        else
        {
            bool anyFilter = s.HasSearch || s.FilterYear || s.FilterSingleDate || s.FilterRangeDate ||
                             s.FilterWeekday || s.HasValidTime || s.FilterChannels || s.FilterToimitus;

            if (!anyFilter)
            {
                finalRows = new List<TvlrRow>(_allPrograms);
            }
            else
            {
                var items = _allPrograms;
                int searchStart = 0;
                int searchEnd = items.Length;

                // _allPrograms on lajiteltu päivämäärän mukaan: rajataan hakualue binäärihaulla O(log N)
                if (s.FilterSingleDate)
                {
                    searchStart = EtsiPvmAlaraja(items, s.SingleDate);
                    searchEnd = EtsiPvmYlaraja(items, searchStart, s.SingleDate);
                }
                else if (s.FilterRangeDate || s.FilterYear)
                {
                    DateTime minDate = DateTime.MinValue;
                    DateTime maxDate = DateTime.MaxValue;

                    if (s.FilterRangeDate)
                    {
                        minDate = s.RangeStart;
                        maxDate = s.RangeEnd;
                    }
                    if (s.FilterYear)
                    {
                        int y = Math.Clamp(s.TargetYear, 1, 9999);
                        var yStart = new DateTime(y, 1, 1);
                        var yEnd = new DateTime(y, 12, 31);
                        if (yStart > minDate) minDate = yStart;
                        if (yEnd < maxDate) maxDate = yEnd;
                    }

                    if (minDate > maxDate)
                    {
                        return new List<TvlrRow>(0);
                    }

                    if (minDate > DateTime.MinValue)
                        searchStart = EtsiPvmAlaraja(items, minDate);
                    if (maxDate < DateTime.MaxValue)
                        searchEnd = EtsiPvmYlaraja(items, searchStart, maxDate);
                }

                int totalItems = searchEnd - searchStart;
                if (totalItems <= 0)
                {
                    return new List<TvlrRow>(0);
                }

                if (totalItems < 8192)
                {
                    finalRows = new List<TvlrRow>(Math.Min(512, totalItems));
                    for (int i = searchStart; i < searchEnd; i++)
                    {
                        if ((i & 1023) == 0 && token.IsCancellationRequested) return new List<TvlrRow>(0);
                        var x = items[i];
                        if (TasmaaSuodattimiin(x, s)) finalRows.Add(x);
                    }
                }
                else
                {
                    finalRows = SuodataRinnakkainSpan(items, searchStart, searchEnd, s, token);
                    if (token.IsCancellationRequested) return new List<TvlrRow>(0);
                }
            }
        }

        if (!alreadySorted)
        {
            JarjestaTulokset(finalRows, s.SortType, s.SortDescending, token);
            if (token.IsCancellationRequested) return new List<TvlrRow>(0);
        }

        if (!string.IsNullOrWhiteSpace(s.Korostus))
        {
            for (int i = 0; i < finalRows.Count; i++)
            {
                var row = finalRows[i];
                row.OnkoKorostettu = row.Nimi.Contains(s.Korostus, StringComparison.OrdinalIgnoreCase);
            }
        }

        lock (_searchCacheLock)
        {
            _lastSearchCache = (s, finalRows);
        }

        return finalRows;
    }

    private static List<TvlrRow> SuodataRinnakkainLista(List<TvlrRow> items, string needle, CancellationToken token)
    {
        int totalItems = items.Count;
        int coreCount = Environment.ProcessorCount;
        int chunkSize = (totalItems + coreCount - 1) / coreCount;
        var resultsPerCore = new List<TvlrRow>[coreCount];

        Parallel.For(0, coreCount, new ParallelOptions { CancellationToken = token }, core =>
        {
            int start = core * chunkSize;
            int end = Math.Min(start + chunkSize, totalItems);
            if (start >= end)
            {
                resultsPerCore[core] = new List<TvlrRow>(0);
                return;
            }

            var localList = new List<TvlrRow>(Math.Min(1024, end - start));
            for (int i = start; i < end; i++)
            {
                if ((i & 1023) == 0 && token.IsCancellationRequested) return;
                var x = items[i];
                if (x.NimiNormalized.Contains(needle, StringComparison.Ordinal)) localList.Add(x);
            }
            resultsPerCore[core] = localList;
        });

        return YhdistaRinnakkaisTulokset(resultsPerCore, token);
    }

    private static List<TvlrRow> SuodataRinnakkainSpan(TvlrRow[] items, int searchStart, int searchEnd, SearchSnapshot s, CancellationToken token)
    {
        int totalItems = searchEnd - searchStart;
        int coreCount = Environment.ProcessorCount;
        int chunkSize = (totalItems + coreCount - 1) / coreCount;
        var resultsPerCore = new List<TvlrRow>[coreCount];

        Parallel.For(0, coreCount, new ParallelOptions { CancellationToken = token }, core =>
        {
            int start = searchStart + core * chunkSize;
            int end = Math.Min(start + chunkSize, searchEnd);
            if (start >= end)
            {
                resultsPerCore[core] = new List<TvlrRow>(0);
                return;
            }

            var localList = new List<TvlrRow>(Math.Min(1024, end - start));
            for (int i = start; i < end; i++)
            {
                if ((i & 1023) == 0 && token.IsCancellationRequested) return;
                var x = items[i];
                if (TasmaaSuodattimiin(x, s)) localList.Add(x);
            }
            resultsPerCore[core] = localList;
        });

        return YhdistaRinnakkaisTulokset(resultsPerCore, token);
    }

    private static List<TvlrRow> YhdistaRinnakkaisTulokset(List<TvlrRow>[] resultsPerCore, CancellationToken token)
    {
        if (token.IsCancellationRequested) return new List<TvlrRow>(0);

        int matchCount = 0;
        for (int i = 0; i < resultsPerCore.Length; i++)
        {
            if (resultsPerCore[i] != null) matchCount += resultsPerCore[i].Count;
        }

        var finalRows = new List<TvlrRow>(matchCount);
        for (int i = 0; i < resultsPerCore.Length; i++)
        {
            if (resultsPerCore[i] != null && resultsPerCore[i].Count > 0)
            {
                finalRows.AddRange(resultsPerCore[i]);
            }
        }
        return finalRows;
    }

    private static bool TasmaaSuodattimiin(TvlrRow x, SearchSnapshot s)
    {
        if (s.FilterYear && x.Vuosi != s.TargetYear) return false;
        if (s.FilterSingleDate && x.Paiva != s.SingleDate) return false;
        if (s.FilterRangeDate && (x.Paiva < s.RangeStart || x.Paiva > s.RangeEnd)) return false;
        if (s.FilterWeekday && x.Viikonpaiva != s.TargetDay) return false;

        if (s.HasValidTime && x.KelloTimeSpan.HasValue)
        {
            var kello = x.KelloTimeSpan.Value;
            if (kello < s.AlkuKello || kello > s.LoppuKello) return false;
        }

        if (s.FilterToimitus && !string.Equals(x.TEKI, s.TargetToimitus, StringComparison.Ordinal)) return false;
        if (s.FilterChannels)
        {
            if (s.SingleChannel != null)
            {
                if (!string.Equals(x.VerkkoNimi, s.SingleChannel, StringComparison.Ordinal)) return false;
            }
            else if (!s.SelectedChannels.Contains(x.VerkkoNimi))
            {
                return false;
            }
        }

        if (s.HasSearch)
        {
            bool match = x.NimiNormalized.Contains(s.NormalizedSearch, StringComparison.Ordinal);
            if (!match && s.SearchDesc && x.TIETOJA.Length > 0)
            {
                match = x.TIETOJA.Contains(s.RawSearch, StringComparison.OrdinalIgnoreCase);
            }
            if (!match) return false;
        }

        return true;
    }

    private static void JarjestaTulokset(List<TvlrRow> rows, string sortType, bool descending, CancellationToken token)
    {
        if (rows.Count <= 1) return;
        if (sortType == "date")
        {
            if (descending) rows.Reverse();
            return;
        }

        Comparison<TvlrRow>? cmp = sortType switch
        {
            "weekday" => (a, b) => VertaaViikonpaivaa(a, b, descending),
            "time" => (a, b) => VertaaAikaa(a.KelloTimeSpan, b.KelloTimeSpan, descending, a, b),
            "duration" => (a, b) => VertaaAikaa(a.KestoTimeSpan, b.KestoTimeSpan, descending, a, b),
            "channel" => (a, b) => VertaaTekstia(a.VerkkoNimi, b.VerkkoNimi, descending, a, b),
            "desc" => (a, b) => VertaaTekstia(a.TIETOJA, b.TIETOJA, descending, a, b),
            "name" => (a, b) => VertaaTekstia(a.Nimi, b.Nimi, descending, a, b),
            "teks" => (a, b) => VertaaTekstia(a.TEKS, b.TEKS, descending, a, b),
            "selo" => (a, b) => VertaaTekstia(a.SELO, b.SELO, descending, a, b),
            "teki" => (a, b) => VertaaTekstia(a.TEKI, b.TEKI, descending, a, b),
            _ => null
        };
        if (cmp == null) return;

        if (rows.Count < 16_384)
        {
            CollectionsMarshal.AsSpan(rows).Sort(cmp);
            return;
        }

        var arr = rows.ToArray();
        ParallelSortArray(arr, cmp, token);
        if (!token.IsCancellationRequested)
        {
            arr.CopyTo(CollectionsMarshal.AsSpan(rows));
        }
    }

    private static void ParallelSortArray(TvlrRow[] arr, Comparison<TvlrRow> cmp, CancellationToken token)
    {
        if (arr.Length <= 1) return;
        if (arr.Length < 16_384 || Environment.ProcessorCount <= 1)
        {
            Array.Sort(arr, Comparer<TvlrRow>.Create(cmp));
            return;
        }

        var tmp = new TvlrRow[arr.Length];
        int maxDepth = Math.Clamp((int)Math.Ceiling(Math.Log2(Environment.ProcessorCount)) + 1, 2, 6);
        var comparer = Comparer<TvlrRow>.Create(cmp);
        ParallelMergeSortCore(arr, tmp, 0, arr.Length, cmp, comparer, maxDepth, token);
    }

    private static void ParallelMergeSortCore(
        TvlrRow[] src,
        TvlrRow[] tmp,
        int left,
        int right,
        Comparison<TvlrRow> cmp,
        IComparer<TvlrRow> comparer,
        int depth,
        CancellationToken token)
    {
        int len = right - left;
        if (len <= 1 || token.IsCancellationRequested) return;
        if (len < 16_384 || depth <= 0)
        {
            Array.Sort(src, left, len, comparer);
            return;
        }

        int mid = left + (len >> 1);
        Parallel.Invoke(
            () => ParallelMergeSortCore(src, tmp, left, mid, cmp, comparer, depth - 1, token),
            () => ParallelMergeSortCore(src, tmp, mid, right, cmp, comparer, depth - 1, token)
        );
        if (token.IsCancellationRequested) return;

        if (cmp(src[mid - 1], src[mid]) <= 0) return;

        if (len >= 65_536 && depth > 0)
        {
            ParallelMerge(src, tmp, left, mid, mid, right, left, cmp, depth, token);
        }
        else
        {
            SequentialMerge(src, tmp, left, mid, mid, right, left, cmp);
        }

        if (!token.IsCancellationRequested)
        {
            Array.Copy(tmp, left, src, left, len);
        }
    }

    private static void ParallelMerge(
        TvlrRow[] src,
        TvlrRow[] dst,
        int l1, int r1,
        int l2, int r2,
        int outStart,
        Comparison<TvlrRow> cmp,
        int depth,
        CancellationToken token)
    {
        int len1 = r1 - l1;
        int len2 = r2 - l2;
        if (len1 + len2 < 65_536 || depth <= 0 || len1 == 0 || len2 == 0)
        {
            SequentialMerge(src, dst, l1, r1, l2, r2, outStart, cmp);
            return;
        }

        if (len1 < len2)
        {
            (l1, r1, len1, l2, r2, len2) = (l2, r2, len2, l1, r1, len1);
        }

        int mid1 = l1 + (len1 >> 1);
        var pivot = src[mid1];

        int lo = l2, hi = r2;
        while (lo < hi)
        {
            int m = lo + ((hi - lo) >> 1);
            if (cmp(src[m], pivot) < 0) lo = m + 1;
            else hi = m;
        }
        int mid2 = lo;
        int outMid = outStart + (mid1 - l1) + (mid2 - l2);
        dst[outMid] = pivot;

        Parallel.Invoke(
            () => ParallelMerge(src, dst, l1, mid1, l2, mid2, outStart, cmp, depth - 1, token),
            () => ParallelMerge(src, dst, mid1 + 1, r1, mid2, r2, outMid + 1, cmp, depth - 1, token)
        );
    }

    private static void SequentialMerge(
        TvlrRow[] src,
        TvlrRow[] dst,
        int l1, int r1,
        int l2, int r2,
        int outPos,
        Comparison<TvlrRow> cmp)
    {
        while (l1 < r1 && l2 < r2)
        {
            if (cmp(src[l1], src[l2]) <= 0) dst[outPos++] = src[l1++];
            else dst[outPos++] = src[l2++];
        }
        while (l1 < r1) dst[outPos++] = src[l1++];
        while (l2 < r2) dst[outPos++] = src[l2++];
    }

    private static int VertaaPvmJaKello(TvlrRow a, TvlrRow b)
    {
        int c = a.Paiva.Ticks.CompareTo(b.Paiva.Ticks);
        if (c != 0) return c;
        bool hasA = a.KelloTimeSpan.HasValue;
        bool hasB = b.KelloTimeSpan.HasValue;
        if (hasA == hasB)
            return hasA ? a.KelloTimeSpan.GetValueOrDefault().Ticks.CompareTo(b.KelloTimeSpan.GetValueOrDefault().Ticks) : 0;
        return hasA ? 1 : -1;
    }

    private static int VertaaViikonpaivaa(TvlrRow a, TvlrRow b, bool descending)
    {
        int wa = (a.Viikonpaiva + 6) % 7;
        int wb = (b.Viikonpaiva + 6) % 7;
        int c = wa.CompareTo(wb);
        if (descending) c = -c;
        return c != 0 ? c : a.GlobalIndex.CompareTo(b.GlobalIndex);
    }

    private static int VertaaAikaa(TimeSpan? valA, TimeSpan? valB, bool descending, TvlrRow a, TvlrRow b)
    {
        bool hasA = valA.HasValue;
        bool hasB = valB.HasValue;
        if (!hasA && !hasB) return a.GlobalIndex.CompareTo(b.GlobalIndex);
        if (!hasA) return 1;
        if (!hasB) return -1;

        int c = valA.GetValueOrDefault().Ticks.CompareTo(valB.GetValueOrDefault().Ticks);
        if (descending) c = -c;
        return c != 0 ? c : a.GlobalIndex.CompareTo(b.GlobalIndex);
    }

    private static int VertaaTekstia(string? valA, string? valB, bool descending, TvlrRow a, TvlrRow b)
    {
        if (ReferenceEquals(valA, valB)) return a.GlobalIndex.CompareTo(b.GlobalIndex);

        bool emptyA = string.IsNullOrEmpty(valA);
        bool emptyB = string.IsNullOrEmpty(valB);
        if (emptyA && emptyB) return a.GlobalIndex.CompareTo(b.GlobalIndex);
        if (emptyA) return 1;
        if (emptyB) return -1;

        int c = FiCompare.Compare(valA, valB, CompareOptions.IgnoreCase);
        if (descending) c = -c;
        return c != 0 ? c : a.GlobalIndex.CompareTo(b.GlobalIndex);
    }
    
    // TIETOKANNAN LATAUS & HALLINTA
    private async Task LataaTietokantaTaustallaAsync()
    {
        string db = Path.Combine(AppContext.BaseDirectory, "TVLR.db");
        _dbPath = db;
        if (!File.Exists(db))
        {
            Dispatcher.UIThread.Post(() =>
            {
                OnkoTietokantaLatautumassa = false;
                StatusTeksti = "TVLR.db tietokantaa ei löytynyt.";
            });
            return;
        }

        await LataaTietokantaPolustaAsync(db);
    }

    public async Task LataaTietokantaPolustaAsync(string dbPath)
    {
        _dbPath = dbPath;

        Dispatcher.UIThread.Post(() =>
        {
            OnkoTietokantaLatautumassa = true;
            StatusTeksti = "Valmistellaan tietokantaa muistiin...";
        });

        try
        {
            _conn?.Close();
            _conn?.Dispose();

            _conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadWriteCreate;Cache=Shared");
            _conn.Open();

            EnsureDatabaseCompatibility(_conn);

            using (var cmd = _conn.CreateCommand())
            {
                cmd.CommandText = @"
                    PRAGMA cache_size = -64000;
                    PRAGMA mmap_size = 268435456;
                    PRAGMA temp_store = MEMORY;
                ";
                cmd.ExecuteNonQuery();
            }

            int estimatedRows = GetEstimatedRowCount(_conn);
            var (allRows, toimituksetList) = LoadAllPrograms(_conn, estimatedRows);
            lock (_searchCacheLock)
            {
                _lastSearchCache = null;
            }
            _allPrograms = allRows;

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                OnkoTietokantaLatautumassa = false;
                string savedToimitus = string.IsNullOrWhiteSpace(Toimitus) ? "Kaikki" : Toimitus;
                IsLoadingState = true;
                Toimitukset = toimituksetList;
                Toimitus = toimituksetList.Contains(savedToimitus) ? savedToimitus : "Kaikki";
                IsLoadingState = false;
                TeeSuodatusHeti();
                PaivitaIkkunaOtsikko();
            });
        }
        catch (Exception ex)
        {
            Dispatcher.UIThread.Post(() =>
            {
                OnkoTietokantaLatautumassa = false;
                StatusTeksti = $"Virhe ladattaessa tietokantaa: {ex.Message}";
            });
        }
    }

    private static int GetEstimatedRowCount(SqliteConnection conn)
    {
        try
        {
            using var statCmd = conn.CreateCommand();
            statCmd.CommandText = "SELECT stat FROM sqlite_stat1 WHERE tbl = 'programs' LIMIT 1;";
            var statVal = statCmd.ExecuteScalar()?.ToString();
            if (!string.IsNullOrEmpty(statVal))
            {
                int sp = statVal.IndexOf(' ');
                var token = sp > 0 ? statVal.AsSpan(0, sp) : statVal.AsSpan();
                if (int.TryParse(token, out int statCount) && statCount > 0)
                    return statCount;
            }
        }
        catch { }

        try
        {
            using var maxCmd = conn.CreateCommand();
            maxCmd.CommandText = "SELECT COALESCE(MAX(rowid), 0) FROM programs;";
            var scalar = maxCmd.ExecuteScalar();
            if (scalar != null) return Convert.ToInt32(scalar);
        }
        catch { }

        return 0;
    }

    private static void EnsureDatabaseCompatibility(SqliteConnection conn)
    {
        try
        {
            using var checkCmd = conn.CreateCommand();
            checkCmd.CommandText = "PRAGMA table_info(programs);";
            bool hasTietoja = false;
            using (var reader = checkCmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    string col = reader["name"]?.ToString() ?? "";
                    if (col.Equals("tietoja", StringComparison.OrdinalIgnoreCase))
                    {
                        hasTietoja = true;
                        break;
                    }
                }
            }

            if (!hasTietoja)
            {
                using var alterCmd = conn.CreateCommand();
                alterCmd.CommandText = "ALTER TABLE programs ADD COLUMN tietoja TEXT DEFAULT '';";
                alterCmd.ExecuteNonQuery();
            }
        }
        catch { }
    }

    private readonly record struct DateMeta(DateTime Paiva, int Vuosi, byte Viikonpaiva, string VkopvStr, string PaivaStr);
    private readonly record struct TimeMeta(TimeSpan? KelloTimeSpan, string KelloStr);
    private readonly record struct DurationMeta(TimeSpan KestoTimeSpan, string KestoStr);

    private static readonly string[] WeekdayNames = { "su", "ma", "ti", "ke", "to", "pe", "la" };
    private static string GetWeekdayShortFi(DateTime dt)
    {
        int dow = (int)dt.DayOfWeek;
        return (dow >= 0 && dow < WeekdayNames.Length) ? WeekdayNames[dow] : "";
    }

    private static TimeSpan? ParseTime(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var span = s.AsSpan().Trim();
        int sep = span.IndexOfAny('.', ':');
        if (sep > 0)
        {
            if (int.TryParse(span[..sep], out int h) && int.TryParse(span[(sep + 1)..], out int m))
            {
                return new TimeSpan(h, m, 0);
            }
        }
        else if (int.TryParse(span, out int hOnly))
        {
            return new TimeSpan(hOnly, 0, 0);
        }
        return null;
    }

    private static readonly DateTime Cutoff1992_12_31 = new(1992, 12, 31);
    private static readonly DateTime Cutoff1993_01_01 = new(1993, 1, 1);
    private static readonly DateTime Cutoff2001_08_15 = new(2001, 8, 15);
    private static readonly DateTime Cutoff2007_04_01 = new(2007, 4, 1);

    private (TvlrRow[] Rows, List<string> Toimitukset) LoadAllPrograms(SqliteConnection conn, int totalRows)
    {
        var rows = new List<TvlrRow>(totalRows > 0 ? totalRows + 64 : 1000000);
        const string sql = "SELECT docn, nimi, pvm, kello, kesto, verkko, teks, selo, teki, tietoja FROM programs";

        using var cmd = new SqliteCommand(sql, conn);
        using var reader = cmd.ExecuteReader();

        int ordDocn = reader.GetOrdinal("docn");
        int ordNimi = reader.GetOrdinal("nimi");
        int ordPvm = reader.GetOrdinal("pvm");
        int ordKello = reader.GetOrdinal("kello");
        int ordKesto = reader.GetOrdinal("kesto");
        int ordVerkko = reader.GetOrdinal("verkko");
        int ordTeks = reader.GetOrdinal("teks");
        int ordSelo = reader.GetOrdinal("selo");
        int ordTeki = reader.GetOrdinal("teki");
        int ordTietoja = reader.GetOrdinal("tietoja");

        var stringPool = new Dictionary<string, string>(2048, StringComparer.Ordinal);
        string PoolStr(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            if (stringPool.TryGetValue(s, out var existing)) return existing;
            stringPool[s] = s;
            return s;
        }

        var dateCache = new Dictionary<string, DateMeta>(9000, StringComparer.Ordinal);
        var timeCache = new Dictionary<string, TimeMeta>(1600, StringComparer.Ordinal);
        var durationCache = new Dictionary<int, DurationMeta>(4096);
        var nimiCache = new Dictionary<string, (string PooledNimi, string Normalized)>(65536, StringComparer.Ordinal);
        var toimituksetSet = new HashSet<string>(512, StringComparer.Ordinal);

        string? lastPvmRaw = null;
        DateMeta lastDateMeta = new(DateTime.MinValue, 1, (byte)DateTime.MinValue.DayOfWeek, "", "");

        string? lastKelloRaw = null;
        TimeMeta lastTimeMeta = new(null, "");

        var sw = Stopwatch.StartNew();
        int counter = 0;
        const int updateStep = 30000;

        while (reader.Read())
        {
            counter++;

            if (counter % updateStep == 0 && totalRows > 0)
            {
                double elapsedSec = sw.Elapsed.TotalSeconds;
                if (elapsedSec > 0.25)
                {
                    double rowsPerSec = counter / elapsedSec;
                    double remainingSec = Math.Max(0, (totalRows - counter) / rowsPerSec);
                    int pct = Math.Min(99, (int)((counter / (double)totalRows) * 100));

                    string etaTeksti = remainingSec < 60
                        ? $"{Math.Ceiling(remainingSec)} s"
                        : $"{(int)(remainingSec / 60)} min {Math.Ceiling(remainingSec % 60)} s";

                    Dispatcher.UIThread.Post(() =>
                    {
                        StatusTeksti = $"Ladataan tietokantaa muistiin... {pct} % ({counter:N0} / {totalRows:N0}) – ETA: ~{etaTeksti}";
                    });
                }
            }

            string pvmStrRaw = reader.IsDBNull(ordPvm) ? string.Empty : reader.GetString(ordPvm);
            DateMeta dateMeta;
            if (string.Equals(pvmStrRaw, lastPvmRaw, StringComparison.Ordinal))
            {
                dateMeta = lastDateMeta;
            }
            else if (pvmStrRaw.Length == 0)
            {
                dateMeta = new DateMeta(DateTime.MinValue, 1, (byte)DateTime.MinValue.DayOfWeek, "", "");
                lastPvmRaw = pvmStrRaw;
                lastDateMeta = dateMeta;
            }
            else if (!dateCache.TryGetValue(pvmStrRaw, out dateMeta))
            {
                if (!DateTime.TryParseExact(pvmStrRaw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime paiva))
                {
                    DateTime.TryParse(pvmStrRaw, out paiva);
                }
                dateMeta = paiva == DateTime.MinValue
                    ? new DateMeta(DateTime.MinValue, 1, (byte)DateTime.MinValue.DayOfWeek, "", "")
                    : new DateMeta(paiva, paiva.Year, (byte)paiva.DayOfWeek, GetWeekdayShortFi(paiva), paiva.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
                dateCache[pvmStrRaw] = dateMeta;
                lastPvmRaw = pvmStrRaw;
                lastDateMeta = dateMeta;
            }
            else
            {
                lastPvmRaw = pvmStrRaw;
                lastDateMeta = dateMeta;
            }

            string kelloStrRaw = reader.IsDBNull(ordKello) ? string.Empty : reader.GetString(ordKello);
            TimeMeta timeMeta;
            if (string.Equals(kelloStrRaw, lastKelloRaw, StringComparison.Ordinal))
            {
                timeMeta = lastTimeMeta;
            }
            else if (kelloStrRaw.Length == 0)
            {
                timeMeta = new TimeMeta(null, "");
                lastKelloRaw = kelloStrRaw;
                lastTimeMeta = timeMeta;
            }
            else if (!timeCache.TryGetValue(kelloStrRaw, out timeMeta))
            {
                TimeSpan? kelloAika = ParseTime(kelloStrRaw);
                string kelloFormatted = kelloAika.HasValue
                    ? $"{(int)kelloAika.Value.TotalHours:00}:{kelloAika.Value.Minutes:00}"
                    : "";
                timeMeta = new TimeMeta(kelloAika, kelloFormatted);
                timeCache[kelloStrRaw] = timeMeta;
                lastKelloRaw = kelloStrRaw;
                lastTimeMeta = timeMeta;
            }
            else
            {
                lastKelloRaw = kelloStrRaw;
                lastTimeMeta = timeMeta;
            }

            int kesto = reader.IsDBNull(ordKesto) ? 0 : reader.GetInt32(ordKesto);
            if (!durationCache.TryGetValue(kesto, out var durMeta))
            {
                TimeSpan kestoAika = TimeSpan.FromSeconds(kesto);
                string kestoStr = kestoAika.TotalHours >= 1
                    ? $"{(int)kestoAika.TotalHours}:{kestoAika.Minutes:00}:{kestoAika.Seconds:00}"
                    : $"{kestoAika.Minutes:00}:{kestoAika.Seconds:00}";
                durMeta = new DurationMeta(kestoAika, kestoStr);
                durationCache[kesto] = durMeta;
            }

            string rawVerkko = reader.IsDBNull(ordVerkko) ? string.Empty : reader.GetString(ordVerkko);
            if (rawVerkko.Length > 0 && (char.IsWhiteSpace(rawVerkko[0]) || char.IsWhiteSpace(rawVerkko[^1])))
                rawVerkko = rawVerkko.Trim();

            string teki = PoolStr(reader.IsDBNull(ordTeki) ? string.Empty : reader.GetString(ordTeki));
            if (teki.Length > 0) toimituksetSet.Add(teki);

            string teks = PoolStr(reader.IsDBNull(ordTeks) ? string.Empty : reader.GetString(ordTeks));
            string selo = PoolStr(reader.IsDBNull(ordSelo) ? string.Empty : reader.GetString(ordSelo));
            string verkkoNimi = PoolStr(HaeVanhaKanavaNimi(rawVerkko, dateMeta.Paiva, teki));

            string rawNimi = reader.IsDBNull(ordNimi) ? string.Empty : reader.GetString(ordNimi);
            string nimi;
            string nimiNormalized;
            if (nimiCache.TryGetValue(rawNimi, out var cachedNimi))
            {
                nimi = cachedNimi.PooledNimi;
                nimiNormalized = cachedNimi.Normalized;
            }
            else
            {
                nimi = rawNimi;
                nimiNormalized = NormalizeSearch(rawNimi);
                if (nimiCache.Count < 100_000)
                {
                    nimiCache[rawNimi] = (nimi, nimiNormalized);
                }
            }

            string docn = reader.IsDBNull(ordDocn) ? string.Empty : reader.GetString(ordDocn);
            string tietoja = reader.IsDBNull(ordTietoja) ? string.Empty : reader.GetString(ordTietoja);
            if (tietoja.Length > 0 && string.IsNullOrWhiteSpace(tietoja))
                tietoja = string.Empty;

            rows.Add(new TvlrRow
            {
                DOCN = docn,
                Nimi = nimi,
                NimiNormalized = nimiNormalized,
                Paiva = dateMeta.Paiva,
                Vuosi = dateMeta.Vuosi,
                Viikonpaiva = dateMeta.Viikonpaiva,
                KelloTimeSpan = timeMeta.KelloTimeSpan,
                KestoTimeSpan = durMeta.KestoTimeSpan,
                TEKS = teks,
                SELO = selo,
                TEKI = teki,
                TIETOJA = tietoja,

                VkopvStr = dateMeta.VkopvStr,
                PaivaStr = dateMeta.PaivaStr,
                KelloStr = timeMeta.KelloStr,
                KestoStr = durMeta.KestoStr,
                VerkkoNimi = verkkoNimi
            });
        }

        Dispatcher.UIThread.Post(() => StatusTeksti = "Järjestetään ohjelmatietoja muistissa...");

        nimiCache.Clear();
        dateCache.Clear();
        timeCache.Clear();
        durationCache.Clear();
        stringPool.Clear();

        var sortedArray = rows.ToArray();
        rows.Clear();
        ParallelSortArray(sortedArray, VertaaPvmJaKello, CancellationToken.None);
        for (int i = 0; i < sortedArray.Length; i++)
        {
            sortedArray[i].GlobalIndex = i;
        }

        var toimituksetList = new List<string>(toimituksetSet.Count + 1) { "Kaikki" };
        if (toimituksetSet.Count > 0)
        {
            var sortedTeki = new List<string>(toimituksetSet);
            sortedTeki.Sort(StringComparer.Ordinal);
            toimituksetList.AddRange(sortedTeki);
        }

        return (sortedArray, toimituksetList);
    }

    private static string HaeVanhaKanavaNimi(string verkko, DateTime paiva, string? teki)
    {
        return verkko switch
        {
            "1" => paiva < Cutoff1993_01_01 && teki == "MTV" ? "MTV1" : "YLE TV1",
            "2" => paiva < Cutoff1993_01_01 && teki == "MTV" ? "MTV2" : "YLE TV2",
            "3" => paiva <= Cutoff1992_12_31 ? "Kolmoskanava" : "MTV3",
            "4" => "Nelonen",
            "6" => paiva < Cutoff2001_08_15 ? "TVTV!" : "Subtv",
            "13" => "Yle Fem",
            "14" => "Yle Teema",
            "8" => "Yle Extra",
            "15" => "YLE24",
            "22" => "TV Finland",
            "30" => "MTV3+",
            "31" => "Urheilukanava",
            "40" => "MTV3 Max",
            "42" => paiva >= Cutoff2007_04_01 ? "Subtv Leffa" : "MTV3 Leffa",
            "43" => "Subtv Juniori",
            _ => verkko
        };
    }

    private static string NormalizeSearch(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";

        bool needsUnicodeFormD = false;
        Span<char> buf = s.Length <= 256 ? stackalloc char[s.Length] : new char[s.Length];
        int len = 0;

        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c < 128)
            {
                if (c >= 'A' && c <= 'Z') buf[len++] = (char)(c + 32);
                else if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) buf[len++] = c;
            }
            else
            {
                char mapped = c switch
                {
                    'ä' or 'Ä' or 'å' or 'Å' or 'á' or 'Á' or 'à' or 'À' or 'â' or 'Â' or 'ã' or 'Ã' => 'a',
                    'ö' or 'Ö' or 'ó' or 'Ó' or 'ò' or 'Ò' or 'ô' or 'Ô' or 'õ' or 'Õ' => 'o',
                    'ü' or 'Ü' or 'ú' or 'Ú' or 'ù' or 'Ù' or 'û' or 'Û' => 'u',
                    'é' or 'É' or 'è' or 'È' or 'ê' or 'Ê' or 'ë' or 'Ë' => 'e',
                    _ => '\0'
                };
                if (mapped != '\0')
                {
                    buf[len++] = mapped;
                }
                else
                {
                    needsUnicodeFormD = true;
                    break;
                }
            }
        }

        if (!needsUnicodeFormD)
        {
            return len == 0 ? "" : new string(buf[..len]);
        }

        var normalized = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
        }
        return sb.ToString();
    }
    
    // TIETOKANNAN PÄIVITYS
    private int MergeDatabases(string downloadedDb)
    {
        if (_conn == null) return 0;

        string tempCopy = downloadedDb + ".tmp";
        File.Copy(downloadedDb, tempCopy, true);

        using var attachCmd = _conn.CreateCommand();
        attachCmd.CommandText = $"ATTACH DATABASE '{tempCopy.Replace("'", "''")}' AS newdb;";
        attachCmd.ExecuteNonQuery();

        using var insertCmd = _conn.CreateCommand();
        insertCmd.CommandText = @"
            INSERT OR IGNORE INTO programs
            (
                docn, nimi, pvm, kello, kesto, verkko, teks, selo, teki, tietoja
            )
            SELECT
                docn, nimi, pvm, kello, kesto, verkko, teks, selo, teki, tietoja
            FROM newdb.programs;
        ";
        int inserted = insertCmd.ExecuteNonQuery();

        using var detachCmd = _conn.CreateCommand();
        detachCmd.CommandText = "DETACH DATABASE newdb;";
        detachCmd.ExecuteNonQuery();

        try { File.Delete(tempCopy); } catch { }
        return inserted;
    }

    private int RemoveDuplicates()
    {
        if (_conn == null) return 0;

        using var countCmd = _conn.CreateCommand();
        countCmd.CommandText = "SELECT COUNT(*) FROM programs;";
        int before = Convert.ToInt32(countCmd.ExecuteScalar());

        using var deleteCmd = _conn.CreateCommand();
        deleteCmd.CommandText = @"
            DELETE FROM programs
            WHERE rowid NOT IN
            (
                SELECT MIN(rowid)
                FROM programs
                GROUP BY
                    docn, nimi, pvm, kello, kesto, verkko, teks, selo, teki, tietoja
            );
        ";
        deleteCmd.ExecuteNonQuery();

        using var countAfterCmd = _conn.CreateCommand();
        countAfterCmd.CommandText = "SELECT COUNT(*) FROM programs;";
        int after = Convert.ToInt32(countAfterCmd.ExecuteScalar());

        return before - after;
    }

    private void OptimizeDatabase()
    {
        if (_conn == null) return;
        using (var vacuumCmd = _conn.CreateCommand())
        {
            vacuumCmd.CommandText = "VACUUM;";
            vacuumCmd.ExecuteNonQuery();
        }
        using (var reindexCmd = _conn.CreateCommand())
        {
            reindexCmd.CommandText = "REINDEX;";
            reindexCmd.ExecuteNonQuery();
        }
        using (var analyzeCmd = _conn.CreateCommand())
        {
            analyzeCmd.CommandText = "ANALYZE;";
            analyzeCmd.ExecuteNonQuery();
        }
    }

    private static int GetLocalDbVersion()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "dbversio.txt");
        if (!File.Exists(path)) return 0;
        if (int.TryParse(File.ReadAllText(path).Trim(), out int v)) return v;
        return 0;
    }

    private static void SetLocalDbVersion(int v)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "dbversio.txt");
        File.WriteAllText(path, v.ToString());
    }

    private async Task DownloadFileAsync(string url, string path)
    {
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        await using var fs = File.Create(path);
        await response.Content.CopyToAsync(fs);
    }

    public async Task TarkistaPaivityksetAsync(Func<string, string, Task<bool>> vahvistaKysely, Action<string, string> naytaViesti, bool manuaalinen)
    {
        try
        {
            StatusTeksti = "Tarkistetaan päivityksiä...";

            string appDir = AppContext.BaseDirectory;
            var localUpdates = Directory.GetFiles(appDir, "*.db")
                .Where(x => Path.GetFileName(x).StartsWith("update_v", StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x)
                .ToList();

            if (localUpdates.Count > 0)
            {
                int totalInsertedLocal = 0;
                int duplicatesRemovedLocal = 0;

                foreach (string localDb in localUpdates)
                {
                    string fileName = Path.GetFileName(localDb);
                    StatusTeksti = $"Asennetaan paikallinen päivitys: {fileName}...";

                    int inserted = await Task.Run(() => MergeDatabases(localDb));
                    totalInsertedLocal += inserted;

                    duplicatesRemovedLocal += await Task.Run(RemoveDuplicates);

                    try { File.Delete(localDb); } catch { }
                }

                StatusTeksti = "Optimoidaan tietokantaa...";
                await Task.Run(OptimizeDatabase);

                int newestLocalVersion = 0;
                foreach (string localDb in localUpdates)
                {
                    string name = Path.GetFileNameWithoutExtension(localDb);
                    string number = name.Replace("update_v", "", StringComparison.OrdinalIgnoreCase);
                    if (int.TryParse(number, out int v) && v > newestLocalVersion)
                        newestLocalVersion = v;
                }

                if (newestLocalVersion > 0)
                {
                    SetLocalDbVersion(newestLocalVersion);
                }

                StatusTeksti = "Ladataan päivitettyä tietokantaa muistiin...";
                if (!string.IsNullOrEmpty(_dbPath))
                {
                    await LataaTietokantaPolustaAsync(_dbPath);
                }

                naytaViesti(
                    $"Paikalliset päivitykset asennettu!\n\nLisättiin {totalInsertedLocal:N0} ohjelmaa.\nPoistettiin {duplicatesRemovedLocal:N0} kaksoiskappaletta.",
                    "Paikallinen päivitys"
                );
                return;
            }

            // Verkkopäivitys
            string json = await Http.GetStringAsync("https://telkkari.tv/tvlr/version.json");
            var serverInfo = JsonSerializer.Deserialize<VersionInfo>(json, VersionJsonOptions);

            if (serverInfo == null)
            {
                if (manuaalinen) naytaViesti("Virhe version tarkistuksessa.", "Virhe");
                StatusTeksti = "Päivitystietojen luku epäonnistui.";
                return;
            }

            int localVersion = GetLocalDbVersion();
            serverInfo.updates.Sort((a, b) => a.version.CompareTo(b.version));

            if (serverInfo.version <= localVersion)
            {
                StatusTeksti = "Tietokanta on ajan tasalla.";
                return;
            }

            var updatesToInstall = serverInfo.updates
                .Where(x => x.version > localVersion)
                .OrderBy(x => x.version)
                .Select(x => $"v{x.version} - {x.description}")
                .ToList();

            string updateList = string.Join("\n", updatesToInstall);

            bool haluaaLadata = await vahvistaKysely(
                $"Uusia ohjelmatietoja löytyi!\n\nNykyinen versio: {localVersion}\nUusin versio: {serverInfo.version}\n\nPäivitykset:\n{updateList}\n",
                "Tietokannan päivitys"
            );

            if (!haluaaLadata)
            {
                StatusTeksti = $"Näytetään {NaytettavatOhjelmat.Count:N0} ohjelmaa.";
                return;
            }

            int startingVersion = localVersion;
            int totalInserted = 0;
            int duplicatesRemoved = 0;

            StatusTeksti = "Poistetaan vanhoja kaksoiskappaleita...";
            duplicatesRemoved += await Task.Run(RemoveDuplicates);

            foreach (var update in serverInfo.updates.OrderBy(x => x.version))
            {
                if (update.version <= startingVersion) continue;

                StatusTeksti = $"Ladataan päivitystä v{update.version}...";
                string tempDb = Path.Combine(Path.GetTempPath(), update.file);
                string updateUrl = $"https://telkkari.tv/tvlr/{update.file}";

                await DownloadFileAsync(updateUrl, tempDb);

                int inserted = await Task.Run(() => MergeDatabases(tempDb));
                totalInserted += inserted;
                duplicatesRemoved += await Task.Run(RemoveDuplicates);

                GC.Collect();
                GC.WaitForPendingFinalizers();

                try { File.Delete(tempDb); } catch { }
                try { File.Delete(tempDb + ".tmp"); } catch { }
            }

            StatusTeksti = "Optimoidaan tietokantaa...";
            await Task.Run(OptimizeDatabase);

            SetLocalDbVersion(serverInfo.version);

            StatusTeksti = "Ladataan päivitettyä tietokantaa muistiin...";
            if (!string.IsNullOrEmpty(_dbPath))
            {
                await LataaTietokantaPolustaAsync(_dbPath);
            }

            naytaViesti(
                $"Tietokanta päivitetty!\n\nLisättiin yhteensä {totalInserted:N0} ohjelmaa.\nPoistettiin {duplicatesRemoved:N0} kaksoiskappaletta.",
                "Päivitys valmis"
            );
        }
        catch (Exception ex)
        {
            StatusTeksti = "Päivitys epäonnistui.";
            if (manuaalinen)
            {
                naytaViesti($"Päivitys epäonnistui: {ex.Message}", "Virhe");
            }
        }
    }
}
