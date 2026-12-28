// Jedyna gra obslugiwana przez ten instalator.
static class Gry
{
    public static readonly GameDef Purgatory = new(
        "purgatory",
        "Werewolf: The Apocalypse - Purgatory",
        "Purgatory_Data",
        "Purgatory.exe",
        "2463980",
        new[] { "Purgatory", "Werewolf The Apocalypse - Purgatory", "Werewolf The Apocalypse Purgatory" },
        new[] { "Werewolf: The Apocalypse - Purgatory", "Werewolf: The Apocalypse — Purgatory" },
        "purgatory",
        PurgatoryPatcher.Pliki.Select(p => Path.Combine("Purgatory_Data", p.Replace('/', '\\'))).ToArray(),
        Array.Empty<string>())
    {
        EngineCommand = PurgatoryPatcher.Polecenie,
        AfterInstallHint = "Uruchom gre - teksty sa juz po polsku.",
        // Gra nie ma wyboru jezyka: polski zastepuje angielski, wiec kazdy z plikow musi sie roznic od kopii.
        Verify = root =>
        {
            foreach (var rel in PurgatoryPatcher.Pliki)
            {
                var plik = Path.Combine(root, "Purgatory_Data", rel);
                var bak = plik + PlayerInstaller.BackupSuffix;
                if (!File.Exists(plik) || !File.Exists(bak) || PlayerInstaller.Sha256(plik) == PlayerInstaller.Sha256(bak))
                    return $"plik {rel} nie zostal zmieniony";
            }
            return null;
        },
    };

    public static readonly GameDef[] Wszystkie = { Purgatory };
}
