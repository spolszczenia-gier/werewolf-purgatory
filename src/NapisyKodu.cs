// Podmiana napisow w Assembly-CSharp.dll. Nowe napisy trafiaja na koniec tablicy #US, a metadane
// (powiekszone) na koniec ostatniej sekcji pliku. W kodzie metod zmieniaja sie tylko argumenty ldstr.
// Wynik jest bajt w bajt taki sam jak z popraw_dll() w skrypty/pakowacz_dodatki.py.
using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;

static class NapisyKodu
{
    public static byte[] Popraw(byte[] d, JsonArray lista)
    {
        int U16(int o) => BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(o));
        int I32(int o) => BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(o));

        var pe = I32(0x3C);
        int sekcji = U16(pe + 6), opt = pe + 24, tab = opt + U16(pe + 20);
        if (U16(opt) != 0x10B) throw new NiezgodnaGra("format Assembly-CSharp.dll");
        int wyrVa = I32(opt + 32), wyrPlik = I32(opt + 36);
        var s = Enumerable.Range(0, sekcji).Select(i => tab + 40 * i + 8)
            .Select(o => (vs: I32(o), va: I32(o + 4), rs: I32(o + 8), raw: I32(o + 12))).ToArray();
        int Plik(int rva)
        {
            var x = s.First(q => rva >= q.va && rva < q.va + Math.Max(q.vs, q.rs));
            return rva - x.va + x.raw;
        }

        var cli = Plik(I32(opt + 96 + 14 * 8));
        var m = Plik(I32(cli + 8));
        var meta = d.AsSpan(m, I32(cli + 12)).ToArray().ToList();
        var stara = meta.ToArray();
        var p = 16 + BitConverter.ToInt32(stara, 12) + 2;
        int strumieni = BitConverter.ToUInt16(stara, p), usOd = -1, usIle = 0;
        for (p += 2; strumieni > 0; strumieni--)
        {
            var kon = Array.IndexOf(stara, (byte)0, p + 8);
            if (Encoding.ASCII.GetString(stara, p + 8, kon - p - 8) == "#US")
            {
                (usOd, usIle) = (BitConverter.ToInt32(stara, p), BitConverter.ToInt32(stara, p + 4));
                break;
            }
            p += 8 + Wyrownaj(kon - p - 7, 4);
        }
        if (usOd < 0) throw new NiezgodnaGra("brak napisow w Assembly-CSharp.dll");
        var us = stara.AsSpan(usOd, usIle).ToArray().ToList();
        var stare = Napisy(stara.AsSpan(usOd, usIle));

        var miejsca = new Dictionary<string, List<int>>();
        foreach (var w in lista)
        {
            var klucz = (string)w!["sha1"]!;
            if (!stare.TryGetValue(klucz, out var poz)) throw new NiezgodnaGra("inne napisy w Assembly-CSharp.dll");
            // Kod metod lezy przed metadanymi, wiec szukanie ldstr nie zahacza o tablice.
            var gdzie = Uzycia(d.AsSpan(0, m), 0x70000000 | poz);
            if ((string?)w["po"] is { } po)
            {
                var poczatek = miejsca[po][0];
                gdzie = gdzie.Where(x => x > poczatek && x - poczatek <= 200).Take(1).ToList();
            }
            if (gdzie.Count != (int)w["ile"]!) throw new NiezgodnaGra("inny kod w Assembly-CSharp.dll");
            miejsca[klucz] = gdzie;
        }

        var wynik = d.ToList();
        void Ustaw(int o, int v)
        {
            var b = BitConverter.GetBytes(v);
            for (var i = 0; i < 4; i++) wynik[o + i] = b[i];
        }
        foreach (var w in lista)
        {
            var token = 0x70000000 | us.Count;
            us.AddRange(Wpis((string)w!["tekst"]!));
            foreach (var i in miejsca[(string)w["sha1"]!]) Ustaw(i + 1, token);
        }
        Dopelnij(us, 4);
        Dopelnij(meta, 4);
        var naglowek = BitConverter.GetBytes(meta.Count).Concat(BitConverter.GetBytes(us.Count)).ToArray();
        for (var i = 0; i < 8; i++) meta[p + i] = naglowek[i];
        meta.AddRange(us);

        var nr = Enumerable.Range(0, sekcji).MaxBy(i => s[i].va);
        var o = s[nr];
        if (nr != sekcji - 1 || o.raw + o.rs != d.Length) throw new NiezgodnaGra("uklad Assembly-CSharp.dll");
        var przes = Wyrownaj(Math.Max(o.vs, o.rs), 16);
        wynik.AddRange(new byte[przes - o.rs]);
        wynik.AddRange(meta);
        Dopelnij(wynik, wyrPlik);
        Ustaw(tab + 40 * nr + 8, przes + meta.Count);
        Ustaw(tab + 40 * nr + 16, wynik.Count - o.raw);
        Ustaw(opt + 56, Wyrownaj(o.va + przes + meta.Count, wyrVa));
        Ustaw(cli + 8, o.va + przes);
        Ustaw(cli + 12, meta.Count);
        return wynik.ToArray();
    }

    static int Wyrownaj(int n, int doIlu) => (n + doIlu - 1) / doIlu * doIlu;

    static void Dopelnij(List<byte> b, int doIlu) => b.AddRange(new byte[Wyrownaj(b.Count, doIlu) - b.Count]);

    static List<int> Uzycia(ReadOnlySpan<byte> kod, int token)
    {
        Span<byte> wzor = stackalloc byte[5];
        wzor[0] = 0x72;
        BinaryPrimitives.WriteInt32LittleEndian(wzor[1..], token);
        var wynik = new List<int>();
        for (int od = 0, i; (i = kod[od..].IndexOf(wzor)) >= 0; od += i + 1) wynik.Add(od + i);
        return wynik;
    }

    // Skrot SHA-1 napisu -> polozenie w tablicy.
    static Dictionary<string, int> Napisy(ReadOnlySpan<byte> t)
    {
        var wynik = new Dictionary<string, int>();
        for (var i = 1; i < t.Length;)
        {
            var (n, h) = t[i] < 0x80 ? (t[i], 1)
                : t[i] < 0xC0 ? ((t[i] & 0x3F) << 8 | t[i + 1], 2)
                : ((t[i] & 0x1F) << 24 | t[i + 1] << 16 | t[i + 2] << 8 | t[i + 3], 4);
            if (n > 0) wynik[PurgatoryPatcher.Sha1(Encoding.Unicode.GetString(t.Slice(i + h, n - 1)))] = i;
            i += h + n;
        }
        return wynik;
    }

    static byte[] Wpis(string tekst)
    {
        var specjalne = tekst.Any(c => c > 0x7E || c < 9 || c >= 0xE && c < 0x20 || c is '\'' or '-');
        var b = Encoding.Unicode.GetBytes(tekst).Append(specjalne ? (byte)1 : (byte)0).ToArray();
        return (b.Length < 0x80 ? new[] { (byte)b.Length } : new[] { (byte)(0x80 | b.Length >> 8), (byte)b.Length }).Concat(b).ToArray();
    }
}
