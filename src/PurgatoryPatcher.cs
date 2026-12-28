// Werewolf: The Apocalypse - Purgatory: wgrywanie polskiego tekstu z latka.json.
//
// Odpowiednik skryptow pakowacz_*.py, ale bez Pythona i bez angielskiego tekstu w paczce: kazdy wpis
// ma skrot SHA-1 napisu, ktory zastepuje. Gdy cokolwiek sie nie zgadza (inna wersja gry), instalacja
// konczy sie bledem, a PlayerInstaller przywraca oryginaly.
//
//   ink   napisy w skryptach Ink (TextAsset w resources.assets) pod wskazanymi sciezkami
//   fazy  podpowiedz z faza ksiezyca: gra wypisuje wprost identyfikator, wiec zastepuja go warunki
//   pola  pola obiektow Unity: teksty, liczby (rozmiar napisu) i dane czcionek (roznica od oryginalu)
//   kod   napisy w Assembly-CSharp.dll
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

sealed class NiezgodnaGra(string co) : Exception(co);

static class PurgatoryPatcher
{
    public const string Polecenie = "setup-purgatory-pl";
    const string Unity = "2021.3.28f1";
    const string Ink = "resources.assets";
    const string Kod = "Managed/Assembly-CSharp.dll";
    const string Paczki = "StreamingAssets/Bundles/scenes_wod02_";

    public static readonly string[] Pliki =
    {
        Ink, "level1", "level2", "sharedassets0.assets", "sharedassets2.assets", Kod,
        Paczki + "00-prologue.hd", Paczki + "01-day1.hd", Paczki + "02-day2.hd", Paczki + "03-day3.hd",
        Paczki + "04-day4.hd", Paczki + "05-day5.hd", Paczki + "06-day6.hd",
    };

    public static int Setup(string[] args)
    {
        if (args.Length < 1)
        {
            Console.Error.WriteLine($"Uzycie: {Polecenie} <katalog gry>");
            return 1;
        }
        var dane = Path.Combine(Path.GetFullPath(args[0]), "Purgatory_Data");
        var plik = PlayerInstaller.FindResource("translation_work", "purgatory", "latka.json");
        if (plik == null)
        {
            Console.Error.WriteLine("BLAD: brak pliku translation_work/purgatory/latka.json w paczce.");
            return 1;
        }
        try
        {
            var latka = JsonNode.Parse(File.ReadAllText(plik), documentOptions: new JsonDocumentOptions { MaxDepth = 1024 })!;
            Wgraj(dane, latka);
            Console.WriteLine("Polski tekst wgrany.");
            return 0;
        }
        catch (NiezgodnaGra e)
        {
            Console.Error.WriteLine($"BLAD: pliki gry nie pasuja do tego spolszczenia ({e.Message}).");
            Console.Error.WriteLine("Spolszczenie powstalo dla wersji Steam z grudnia 2026. Jesli gra ma juz inne");
            Console.Error.WriteLine("spolszczenie lub mody, uzyj w Steamie \"Sprawdz spojnosc plikow\" i sprobuj ponownie.");
            Console.Error.WriteLine("Jesli to nie pomoze, zglos problem i dolacz plik logu.");
            return 1;
        }
    }

    static void Wgraj(string dane, JsonNode latka)
    {
        var kod = latka["kod"]!.AsArray();
        var ink = latka["ink"]!.AsArray();
        var pola = latka["pola"]!.AsArray().GroupBy(e => (string)e!["plik"]!).ToDictionary(g => g.Key, g => g.Select(e => e!).ToList());
        var obce = pola.Keys.Except(Pliki).ToList();
        if (obce.Count > 0) throw new InvalidDataException("Nieznany plik w latka.json: " + obce[0]);

        Console.WriteLine($"[1/4] Napisy w kodzie gry: {kod.Count}...");
        var dll = Path.Combine(dane, Kod);
        // Typy obiektow gry czytamy z Managed, wiec kod podmieniamy dopiero po wszystkich plikach.
        var nowyDll = NapisyKodu.Popraw(File.ReadAllBytes(dll), kod);

        Console.WriteLine($"[2/4] Dialogi (Ink): {ink.Count} kwestii...");
        PatchInk(dane, ink, latka["fazy"]!);

        Console.WriteLine("[3/4] Interfejs i polskie litery w czcionkach...");
        foreach (var (nazwa, wpisy) in pola.Where(p => !p.Key.EndsWith(".hd")))
            PatchPlik(dane, nazwa, wpisy);

        Console.WriteLine("[4/4] Mapy i tytuly rozdzialow (najdluzszy etap, zwykle okolo minuty)...");
        // Rozpakowanie LZMA idzie w jednym watku na paczke, stad kilka naraz; najwieksze pierwsze.
        var paczki = pola.Where(p => p.Key.EndsWith(".hd")).OrderByDescending(p => new FileInfo(Path.Combine(dane, p.Key)).Length).ToList();
        try
        {
            Parallel.ForEach(Partitioner.Create(paczki, EnumerablePartitionerOptions.NoBuffering),
                new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4) },
                p => PatchPaczka(dane, p.Key, p.Value));
        }
        catch (AggregateException e) when (e.InnerExceptions.OfType<NiezgodnaGra>().FirstOrDefault() is { } n)
        {
            throw n;
        }

        Zapisz(dll, nowyDll);
    }

    // ------------------------------------------------------------------ dialogi

    static void PatchInk(string dane, JsonArray wpisy, JsonNode fazy)
    {
        var sciezka = Path.Combine(dane, Ink);
        var m = Menedzer(dane);
        try
        {
            var inst = m.LoadAssetsFile(sciezka, true);
            var zmiany = new List<AssetsReplacer>();
            foreach (var grupa in wpisy.GroupBy(e => (long)e!["asset"]!))
            {
                var nazwa = (string)grupa.First()!["nazwa"]!;
                var info = inst.file.GetAssetInfo(grupa.Key) ?? throw new NiezgodnaGra($"brak skryptu {nazwa}");
                var pole = m.GetBaseField(inst, info);
                if (pole["m_Name"].AsString != nazwa) throw new NiezgodnaGra($"skrypt {nazwa} ma inna nazwe");

                var tekst = pole["m_Script"].AsString;
                var bom = tekst.StartsWith('\uFEFF') ? "\uFEFF" : "";
                var drzewo = JsonNode.Parse(tekst[bom.Length..], documentOptions: new JsonDocumentOptions { MaxDepth = 4096 })!;
                foreach (var e in grupa)
                {
                    var kroki = e!["sciezka"]!.AsArray();
                    var rodzic = Idz(drzewo, kroki.Take(kroki.Count - 1));
                    var stary = Krok(rodzic, kroki[^1]!);
                    if (stary is not JsonValue v || !v.TryGetValue<string>(out var s) || Sha1(s) != (string)e["sha1"]!)
                        throw new NiezgodnaGra($"{nazwa}: inny tekst pod sciezka {kroki.ToJsonString()}");
                    if (kroki[^1]!.GetValueKind() == JsonValueKind.Number) rodzic!.AsArray()[(int)kroki[^1]!] = (string)e["tekst"]!;
                    else rodzic!.AsObject()[(string)kroki[^1]!] = (string)e["tekst"]!;
                }
                if ((long)fazy["asset"]! == grupa.Key) WstawFazy(drzewo, fazy);

                pole["m_Script"].AsString = bom + drzewo.ToJsonString(new JsonSerializerOptions
                    { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, MaxDepth = 4096 });
                zmiany.Add(new AssetsReplacerFromMemory(inst.file, info, pole));
                Console.WriteLine($"  {nazwa}: {grupa.Count()}");
            }
            ZapiszAssets(m, inst.file, zmiany, sciezka);
        }
        finally { m.UnloadAll(true); }
    }

    static void WstawFazy(JsonNode drzewo, JsonNode fazy)
    {
        var lista = Idz(drzewo, fazy["sciezka"]!.AsArray()) as JsonArray ?? throw new NiezgodnaGra("podpowiedz z faza ksiezyca");
        var od = (int)fazy["od"]!;
        foreach (var stary in fazy["usun"]!.AsArray())
        {
            if (od >= lista.Count || !JsonNode.DeepEquals(lista[od], stary)) throw new NiezgodnaGra("podpowiedz z faza ksiezyca");
            lista.RemoveAt(od);
        }
        foreach (var nowy in fazy["wstaw"]!.AsArray()) lista.Insert(od++, nowy!.DeepClone());
    }

    static JsonNode? Idz(JsonNode? wezel, IEnumerable<JsonNode?> kroki) => kroki.Aggregate(wezel, (w, k) => Krok(w, k!));

    static JsonNode? Krok(JsonNode? wezel, JsonNode krok) => (wezel, krok.GetValueKind()) switch
    {
        (JsonArray a, JsonValueKind.Number) when (int)krok < a.Count => a[(int)krok],
        (JsonObject o, JsonValueKind.String) => o[(string)krok!],
        _ => null,
    };

    // ------------------------------------------------------------------ obiekty Unity

    static void PatchPlik(string dane, string nazwa, List<JsonNode> wpisy)
    {
        var sciezka = Path.Combine(dane, nazwa);
        var m = Menedzer(dane);
        try
        {
            var inst = m.LoadAssetsFile(sciezka, true);
            ZapiszAssets(m, inst.file, Zmiany(m, inst, nazwa, wpisy), sciezka);
            Console.WriteLine($"  {nazwa}: {wpisy.Count}");
        }
        finally { m.UnloadAll(true); }
    }

    static List<AssetsReplacer> Zmiany(AssetsManager m, AssetsFileInstance inst, string nazwa, List<JsonNode> wpisy)
    {
        var wynik = new List<AssetsReplacer>();
        foreach (var grupa in wpisy.GroupBy(e => (long)e["path_id"]!))
        {
            var info = inst.file.GetAssetInfo(grupa.Key) ?? throw new NiezgodnaGra($"{nazwa}: brak obiektu {grupa.Key}");
            var obiekt = m.GetBaseField(inst, info);
            foreach (var e in grupa)
            {
                var gdzie = $"{nazwa}/{grupa.Key} {e["sciezka"]!.ToJsonString()}";
                var pole = obiekt;
                foreach (var k in e["sciezka"]!.AsArray())
                {
                    if (k!.GetValueKind() == JsonValueKind.Number)
                    {
                        var lista = pole["Array"];
                        if (lista.IsDummy || (int)k >= lista.Children.Count) throw new NiezgodnaGra(gdzie);
                        pole = lista[(int)k];
                    }
                    else pole = pole[(string)k!];
                    if (pole.IsDummy) throw new NiezgodnaGra(gdzie);
                }
                if (e["tekst"] is { } tekst)
                {
                    if (Sha1(pole.AsString) != (string)e["sha1"]!) throw new NiezgodnaGra(gdzie);
                    pole.AsString = (string)tekst!;
                }
                else if (e["liczba"] is { } liczba)
                {
                    if (pole.TemplateField.ValueType == AssetValueType.Float) pole.AsFloat = (float)(double)liczba;
                    else if (pole.TemplateField.ValueType == AssetValueType.Bool) pole.AsBool = (double)liczba != 0;
                    else pole.AsInt = (int)(double)liczba;
                }
                else PatchCzcionke(pole["Array"], e, gdzie);
            }
            wynik.Add(new AssetsReplacerFromMemory(inst.file, info, obiekt));
        }
        return wynik;
    }

    static void PatchCzcionke(AssetTypeValueField tablica, JsonNode e, string gdzie)
    {
        var wBajtach = tablica.TemplateField.ValueType == AssetValueType.ByteArray;
        var stare = wBajtach ? tablica.AsByteArray : tablica.Children.Select(x => unchecked((byte)x.AsInt)).ToArray();
        if (Convert.ToHexString(SHA256.HashData(stare)).ToLowerInvariant() != (string)e["sha256"]!) throw new NiezgodnaGra(gdzie);
        var nowe = new MemoryStream();
        foreach (var x in e["roznica"]!.AsArray())
        {
            if (x is JsonArray kopiuj) nowe.Write(stare, (int)kopiuj[0]!, (int)kopiuj[1]!);
            else nowe.Write(Convert.FromBase64String((string)x!));
        }
        if (wBajtach) { tablica.AsByteArray = nowe.ToArray(); return; }
        tablica.Children = nowe.ToArray().Select(b =>
        {
            var z = ValueBuilder.DefaultValueFieldFromArrayTemplate(tablica);
            z.AsInt = unchecked((sbyte)b);
            return z;
        }).ToList();
    }

    static void PatchPaczka(string dane, string nazwa, List<JsonNode> wpisy)
    {
        var sciezka = Path.Combine(dane, nazwa);
        var rozpakowana = sciezka + ".tmp2"; // na dysku, bo rozpakowana ma do 750 MB
        var zegar = Stopwatch.StartNew();
        var m = Menedzer(dane);
        try
        {
            using (var w = new AssetsFileWriter(rozpakowana))
                m.LoadBundleFile(sciezka, false).file.Unpack(w);
            m.UnloadAll(false);

            var paczka = m.LoadBundleFile(rozpakowana, false);
            var inst = m.LoadAssetsFileFromBundle(paczka, 0, false);
            var nowy = new MemoryStream();
            inst.file.Write(new AssetsFileWriter(nowy), 0, Zmiany(m, inst, nazwa, wpisy), m.ClassDatabase);
            m.UnloadAll(true);

            ZapisPaczki.Zapisz(rozpakowana, nowy.ToArray(), sciezka + ".tmp");
            File.Move(sciezka + ".tmp", sciezka, true);
            Console.WriteLine($"  {Path.GetFileName(nazwa)}: {wpisy.Count} ({zegar.Elapsed.TotalSeconds:F0} s)");
        }
        finally
        {
            m.UnloadAll(true);
            PlayerInstaller.DeleteQuietly(rozpakowana);
            PlayerInstaller.DeleteQuietly(sciezka + ".tmp");
        }
    }

    // ------------------------------------------------------------------ pomocnicze

    static void ZapiszAssets(AssetsManager m, AssetsFile plik, List<AssetsReplacer> zmiany, string sciezka)
    {
        using (var w = new AssetsFileWriter(sciezka + ".tmp"))
            plik.Write(w, 0, zmiany, m.ClassDatabase);
        m.UnloadAll(true);
        File.Move(sciezka + ".tmp", sciezka, true);
    }

    static void Zapisz(string sciezka, byte[] dane)
    {
        File.WriteAllBytes(sciezka + ".tmp", dane);
        File.Move(sciezka + ".tmp", sciezka, true);
    }

    internal static string Sha1(string s) => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();

    static AssetsManager Menedzer(string dane)
    {
        var tpk = PlayerInstaller.FindResource(".tools", "uabea", "classdata.tpk")
            ?? throw new FileNotFoundException("Brak pliku classdata.tpk w paczce.");
        var m = new AssetsManager();
        using (var s = File.OpenRead(tpk)) m.LoadClassPackage(s);
        m.LoadClassDatabaseFromPackage(Unity);
        m.MonoTempGenerator = new MonoCecilTempGenerator(Path.Combine(dane, "Managed"));
        return m;
    }
}
