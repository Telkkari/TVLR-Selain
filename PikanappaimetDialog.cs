using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace TVLR_Selain_3;

public static class PikanappaimetDialog
{
    public static void Nayta(Window owner)
    {
        var popup = new Window
        {
            Title = "Pikanäppäimet",
            Icon = owner.Icon,
            Width = 720,
            Height = 650,
            MinWidth = 500,
            MinHeight = 400,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Topmost = SovellusAsetukset.Instance.AinaPaalla,
            FontFamily = SovellusAsetukset.Instance.KayttoliittymaFontti,
            Foreground = SovellusAsetukset.Instance.TekstiVari,
            Background = SovellusAsetukset.Instance.IkkunanTausta
        };

        var mainPanel = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Margin = new Thickness(24, 20, 24, 16)
        };

        // Otsikko
        var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 14), Spacing = 4 };
        headerPanel.Children.Add(new TextBlock
        {
            Text = "TVLR-Selain 3 — Pikanäppäimet",
            FontSize = 18,
            FontWeight = FontWeight.Bold,
            Foreground = SovellusAsetukset.Instance.TekstiVari
        });
        Grid.SetRow(headerPanel, 0);
        mainPanel.Children.Add(headerPanel);

        // Sisältö (ScrollViewer)
        var contentStack = new StackPanel { Spacing = 14 };

        void LisaaOtsikko(string teksti)
        {
            contentStack.Children.Add(new TextBlock
            {
                Text = teksti.ToUpperInvariant(),
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                Foreground = Brushes.DodgerBlue,
                Margin = new Thickness(0, 8, 0, 2)
            });
        }

        void LisaaRivi(string nappain, string kuvaus)
        {
            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("210,*"),
                Margin = new Thickness(0, 2, 0, 2)
            };

            var tbNappain = new TextBlock
            {
                Text = nappain,
                FontWeight = FontWeight.SemiBold,
                Foreground = SovellusAsetukset.Instance.TekstiVari,
                VerticalAlignment = VerticalAlignment.Center
            };

            var tbKuvaus = new TextBlock
            {
                Text = kuvaus,
                Foreground = SovellusAsetukset.Instance.TekstiVari,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };

            Grid.SetColumn(tbNappain, 0);
            Grid.SetColumn(tbKuvaus, 1);
            grid.Children.Add(tbNappain);
            grid.Children.Add(tbKuvaus);

            contentStack.Children.Add(grid);
        }

        // Haku ja navigointi
        LisaaOtsikko("Haku ja tulosten selaus");
        LisaaRivi("Ctrl+F  tai  Alt+H", "Siirry hakukenttään");
        LisaaRivi("Alanuoli / Enter hakukentässä", "Siirry hakutuloksiin");
        LisaaRivi("Shift+Alanuoli", "Siirry suoraan hakutuloksiin (kaikissa tilanteissa)");
        LisaaRivi("F6", "Siirry hakutulosten sarakeotsikoihin (nuolet liikkuvat, Enter/Välilyönti lajittelee, Esc palaa tuloksiin)");
        LisaaRivi("Esc hakutuloksissa", "Palaa hakukenttään");
        LisaaRivi("Välilyönti hakutuloksissa", "Avaa ohjelman kuvausikkuna");
        LisaaRivi("Tuplaklikkaus pvm / kanava", "Asettaa hakusuodattimiin kyseisen päivän ja kanavan");
        LisaaRivi("Hiirenkeskinäppäin", "Avaa kyseisen päivän ja kanavan ohjelmatiedot uuteen välilehteen");
        LisaaRivi("Sarakeotsikon klikkaus", "Järjestää tulokset kyseisen sarakkeen mukaan (nouseva / laskeva)");
        LisaaRivi("Ctrl+Alt+F", "Etsi ja korosta tekstiä hakutuloksista");
        LisaaRivi("Ctrl + Hiiren rulla", "Suurenna tai pienennä hakutulosten fonttikokoa");

        // Suodattimet
        LisaaOtsikko("Suodattimet");
        LisaaRivi("Alt+T", "Avaa tai sulje Toimitus-valikko (nuolet selaavat, välilyönti valitsee)");
        LisaaRivi("Alt+K", "Avaa tai sulje Kanava-valinta (nuolet selaavat, välilyönti valitsee)");
        LisaaRivi("Alt+L", "Avaa tai sulje Lisäsuodattimet-valikko (pienessä ikkunassa)");
        LisaaRivi("Alt+Y", "Hae myös kuvauksesta päälle / pois");
        LisaaRivi("Alt+P  /  Alt+R", "Päivämäärähaku päälle tai pois / Siirry Päivämäärä-kenttään");
        LisaaRivi("Alt+D  /  Alt+O", "Hae vuodella päälle tai pois / Siirry Vuosi-kenttään");
        LisaaRivi("Alt+V  /  Alt+M  /  Alt+U", "Päivämäärävälihaku päälle tai pois / Siirry Alku pvm- tai Loppu pvm -kenttään");
        LisaaRivi("Alt+I  /  Alt+N", "Hae viikonpäivällä päälle tai pois / Siirry Viikonpäivä-valintaan");
        LisaaRivi("Alt+J  /  Alt+E", "Hae kellonajalla päälle tai pois / Siirry Kellonaika-kenttään");
        LisaaRivi("Ctrl+Delete", "Tyhjennä hakukenttä");
        LisaaRivi("Ctrl+Backspace  tai  Alt+S", "Tyhjennä kaikki suodattimet");
        LisaaRivi("Alt+A", "Avaa asetukset (sulje Escillä)");

        // Välilehdet
        LisaaOtsikko("Välilehdet");
        LisaaRivi("Ctrl+T", "Avaa uusi välilehti");
        LisaaRivi("Ctrl+W", "Sulje aktiivinen välilehti");
        LisaaRivi("Ctrl+1 ... Ctrl+9", "Siirry välilehdelle 1–9");
        LisaaRivi("Ctrl+Tab / Ctrl+Shift+Tab", "Siirry seuraavalle / edelliselle välilehdelle");

        // Kopiointi
        LisaaOtsikko("Kopiointi");
        LisaaRivi("Ctrl+C", "Kopioi valitun sarakkeen teksti (tai ohjelman nimi)");
        LisaaRivi("Hiiren oikea painike", "Kopioi klikatun solun teksti leikepöydälle");
        LisaaRivi("F1 – F12", "Pikakopiointinäppäimet");

        // Ohje
        LisaaOtsikko("Ohje");
        LisaaRivi("Shift+F1", "Näytä tämä pikanäppäinohje");

        var scroll = new ScrollViewer
        {
            Content = contentStack,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Grid.SetRow(scroll, 1);
        mainPanel.Children.Add(scroll);

        // Alapalkki ja Sulje-painike
        var btnPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0)
        };
        var btnSulje = new Button
        {
            Content = "Sulje",
            Width = 90,
            Height = 32,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = Brushes.DodgerBlue,
            Foreground = Brushes.White
        };
        btnSulje.Click += (_, __) => popup.Close();
        btnPanel.Children.Add(btnSulje);
        Grid.SetRow(btnPanel, 2);
        mainPanel.Children.Add(btnPanel);

        popup.Content = mainPanel;

        popup.AddHandler(InputElement.KeyDownEvent, (s, e) =>
        {
            if (e.Key == Key.Escape || e.Key == Key.Enter)
            {
                e.Handled = true;
                popup.Close();
            }
        }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);

        popup.Closed += (_, __) =>
        {
            owner.Activate();
            if (owner is MainWindow mw)
            {
                Dispatcher.UIThread.Post(mw.SiirraFokusOhjelmalistaan, DispatcherPriority.Input);
            }
        };

        popup.ShowDialog(owner);
    }
}
