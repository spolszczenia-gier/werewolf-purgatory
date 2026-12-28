// Zapis paczki UnityFS w blokach LZ4 po 128 KB, liczonych na wszystkich rdzeniach.
// AssetBundleFile.Pack z AssetsTools robi to samo w jednym watku: 5 minut zamiast kilkunastu sekund.
using System.Buffers.Binary;
using LZ4ps;

static class ZapisPaczki
{
    const int Blok = 128 * 1024;
    const int NaRaz = 256;

    // rozpakowana: paczka bez kompresji; nowyPlik zastepuje pierwszy wpis (obiekty sceny), reszta bez zmian.
    public static void Zapisz(string rozpakowana, byte[] nowyPlik, string cel)
    {
        using var we = File.OpenRead(rozpakowana);
        var r = new BinaryReader(we);
        var naglowek = new MemoryStream();
        void Napis()
        {
            byte b;
            do { b = r.ReadByte(); naglowek.WriteByte(b); } while (b != 0);
        }
        Napis();
        var wersja = r.ReadBytes(4);
        naglowek.Write(wersja);
        Napis();
        Napis();
        r.ReadInt64();
        var spisSpakowany = U32(r);
        var spisIle = U32(r);
        var flagi = U32(r);
        if (BinaryPrimitives.ReadInt32BigEndian(wersja) < 7 || (flagi & 0x3F) != 0 || (flagi & 0x80) != 0 || spisSpakowany != spisIle)
            throw new NiezgodnaGra("format paczki scen");
        Wyrownaj(we);
        we.Position += 16;
        for (var n = U32(r); n > 0; n--)
        {
            var (pelny, spakowany) = (U32(r), U32(r));
            var kompresja = BinaryPrimitives.ReadUInt16BigEndian(r.ReadBytes(2)) & 0x3F;
            if (kompresja != 0 || pelny != spakowany) throw new NiezgodnaGra("format paczki scen");
        }
        var wpisy = new List<(long od, long ile, uint flagi, byte[] nazwa)>();
        for (var n = U32(r); n > 0; n--)
        {
            var (od, ile, f) = (I64(r), I64(r), U32(r));
            var nazwa = new List<byte>();
            for (byte b; (b = r.ReadByte()) != 0;) nazwa.Add(b);
            wpisy.Add((od, ile, f, nazwa.ToArray()));
        }
        if (wpisy[0].od != 0) throw new NiezgodnaGra("uklad paczki scen");
        if ((flagi & 0x200) != 0) Wyrownaj(we);
        we.Position += wpisy[0].ile;

        var przesuniecie = nowyPlik.Length - wpisy[0].ile;
        var razem = nowyPlik.Length + (we.Length - we.Position);
        var ileBlokow = (int)((razem + Blok - 1) / Blok);
        var spis = new MemoryStream();
        spis.Write(new byte[16]);
        Dopisz(spis, (uint)ileBlokow);
        var tabelaBlokow = spis.Position;
        spis.Write(new byte[10 * ileBlokow]);
        Dopisz(spis, (uint)wpisy.Count);
        for (var i = 0; i < wpisy.Count; i++)
        {
            var (od, ile, f, nazwa) = wpisy[i];
            Dopisz(spis, i == 0 ? 0 : od + przesuniecie);
            Dopisz(spis, i == 0 ? nowyPlik.Length : ile);
            Dopisz(spis, f);
            spis.Write(nazwa);
            spis.WriteByte(0);
        }

        using var wy = File.Create(cel);
        naglowek.WriteTo(wy);
        var miejsceRozmiaru = wy.Position;
        wy.Write(new byte[8]);
        Dopisz(wy, (uint)spis.Length);
        Dopisz(wy, (uint)spis.Length);
        Dopisz(wy, 0x240u); // spis blokow i plikow razem, dane wyrownane do 16; sam spis bez kompresji
        Wyrownaj(wy);
        var miejsceSpisu = wy.Position;
        wy.Position += spis.Length;
        Wyrownaj(wy);

        using var dane = new Zlozony(new MemoryStream(nowyPlik), we);
        spis.Position = tabelaBlokow;
        for (var zostalo = razem; zostalo > 0;)
        {
            var bloki = new List<byte[]>();
            for (; bloki.Count < NaRaz && zostalo > 0; zostalo -= bloki[^1].Length)
            {
                var b = new byte[Math.Min(Blok, zostalo)];
                dane.Czytaj(b);
                bloki.Add(b);
            }
            var spakowane = new byte[bloki.Count][];
            Parallel.For(0, bloki.Count, i => spakowane[i] = LZ4Codec.Encode64(bloki[i], 0, bloki[i].Length));
            for (var i = 0; i < bloki.Count; i++)
            {
                var lepszy = spakowane[i] is { } s && s.Length < bloki[i].Length;
                var zapis = lepszy ? spakowane[i] : bloki[i];
                wy.Write(zapis);
                Dopisz(spis, (uint)bloki[i].Length);
                Dopisz(spis, (uint)zapis.Length);
                spis.Write(new byte[] { 0, (byte)(lepszy ? 2 : 0) });
            }
        }
        var rozmiar = wy.Position;
        wy.Position = miejsceRozmiaru;
        Dopisz(wy, rozmiar);
        wy.Position = miejsceSpisu;
        spis.WriteTo(wy);
    }

    sealed class Zlozony(Stream pierwszy, Stream drugi) : IDisposable
    {
        public void Czytaj(byte[] b)
        {
            var n = pierwszy.ReadAtLeast(b, b.Length, false);
            drugi.ReadExactly(b, n, b.Length - n);
        }
        public void Dispose() => pierwszy.Dispose();
    }

    static uint U32(BinaryReader r) => BinaryPrimitives.ReadUInt32BigEndian(r.ReadBytes(4));
    static long I64(BinaryReader r) => BinaryPrimitives.ReadInt64BigEndian(r.ReadBytes(8));
    static void Wyrownaj(Stream s) => s.Position = (s.Position + 15) / 16 * 16;

    static void Dopisz(Stream s, uint v)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(b, v);
        s.Write(b);
    }

    static void Dopisz(Stream s, long v)
    {
        Span<byte> b = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(b, v);
        s.Write(b);
    }
}
