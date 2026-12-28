# Spolszczenie: Werewolf: The Apocalypse – Purgatory

Nieoficjalne, fanowskie tłumaczenie na polski gry studia Different Tales.

> **Wersja testowa (beta).** Całość jest przetłumaczona i po dwóch redakcjach oraz ślepym czytaniu,
> ale nie przeszła jeszcze pełnego testu w grze. Błędy zgłaszaj w [Issues](../../issues) — z plikiem `instalator-log.txt`
> i, jeśli możesz, zrzutem ekranu.

**Zakres:** cała fabuła obu dróg (23 463 teksty — wszystkie sceny, wybory, dziennik, zakończenia), interfejs, mapy,
napisy zapisane w kodzie gry, tytuły rozdziałów i napisy końcowe. Terminologia według polskiego wydania podręcznika
*Wilkołak: Apokalipsa* (W5).

Gra nie ma wyboru języka — po instalacji teksty są po polsku. Powrót do angielskiego: deinstalacja.

## Instalacja

1. Pobierz `Spolszczenie-Purgatory-<wersja>.zip` ze strony [Releases](../../releases).
2. Rozpakuj **całe** archiwum (prawy przycisk → *Wyodrębnij wszystkie…*).
3. Uruchom **`Zainstaluj spolszczenie.exe`** i poczekaj na napis **GOTOWE** (około minuty).

Instalator sam znajduje grę, sprawdza, czy gra jest wyłączona, robi kopie oryginalnych plików
i wycofuje zmiany przy błędzie. Sprawdza też, czy pliki gry są w wersji, dla której powstało tłumaczenie — jeśli nie, niczego nie zmienia.
Paczki scen są zapisywane w szybszym formacie LZ4, więc gra zajmuje po instalacji około 280 MB więcej, do tego kopie oryginałów.

> Windows pokazuje „System Windows ochronił ten komputer”? **Więcej informacji** → **Uruchom mimo to**.

## Odinstalowanie

`Odinstaluj spolszczenie.bat` — gra wraca do oryginału bit w bit.
Po aktualizacji gry albo „Sprawdź spójność plików” w Steamie uruchom instalator ponownie.

## Jak to działa

Instalator wpisuje polski tekst do skryptu fabuły (Ink, `resources.assets`), napisów interfejsu (`level1`, `level2`,
`sharedassets2.assets`), napisów w `Assembly-CSharp.dll` i tytułów rozdziałów w paczkach scen. Ozdobne kroje dostają
brakujące litery ą ć ę ń ś ź ż (`sharedassets0.assets`). Plik `tlumaczenie/latka.json` zawiera wyłącznie polski tekst;
w miejsce oryginału każdy wpis ma skrót SHA-1 zastępowanego napisu — to nim instalator sprawdza wersję gry.
Kod instalatora: `src/` (budowanie: `python build/zbuduj_paczke.py --wersja <wersja>`, wymaga .NET SDK 8+).

Wersja gry: Steam, build 15036386.

## Prawa

Projekt fanowski, niezwiązany z Different Tales, Walkabout ani Paradox Interactive. *Werewolf: The Apocalypse* i powiązane
znaki należą do Paradox Interactive AB. Wymaga legalnej kopii gry. Repozytorium nie zawiera plików gry ani oryginalnych tekstów.

Tłumaczenie: CC BY-NC-SA 4.0. Licencje komponentów instalatora: `LICENCJE.txt` w paczce.
