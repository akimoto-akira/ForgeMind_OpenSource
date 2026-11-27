# Przewodnik współtworzenia ForgeMind

Dziękujemy za zainteresowanie ForgeMind. Publiczne repozytorium odpowiada wycinkowi wydania OpenSource ForgeMind i zawiera wyłącznie publicznie udostępnione projekty open source, testy oraz projekt przykładowy. Moduły komercyjne (tłumacz domenowy DSL, system licencjonowania itd.) nie znajdują się w publicznym repozytorium, dlatego przed rozpoczęciem współtworzenia zapoznaj się z podziałem zakresów.

## 1. Struktura publicznego repozytorium

Najwyższy poziom wycinka open source (czyli repozytorium, które sklonujesz) wygląda następująco:

```
ForgeMind.sln                          # Rozwiązanie (zawiera odwołania do projektów komercyjnych, patrz niżej)
OpenSource\                            # Projekty open source
  ForgeMindServer\                     # Serwer MCP (host)
  ForgeMind.OfflineEngineKit\          # Wtyczka narzędzi offline silnika (engine/project/launch/build/editor itd.)
  ForgeMind.Assets\                    # Wtyczka odczytu zasobów (asset)
  ForgeMind.Knowledge\                 # Wtyczka wyszukiwania wiedzy (knowledge)
  ForgeMind.Candela\                   # Wtyczka lokalnego modelu tłumaczenia Candela (candela, tylko CPU)
  ForgeMind.Candela.Core\              # Wspólna biblioteka klas Candela (tokenizator BPE / magazyn korpusu / format pakietu modelu / wykrywanie funkcji CPU)
  ForgeMind.EngineScanner\             # Skaner silnika (wiersz poleceń)
  ForgeMind.Scan\                      # Pakowanie skanowania
  ForgeMind.Scan.Abstractions\         # Abstrakcje skanowania
  ForgeMind.Scan.Unreal\               # Implementacja skanowania UE (DocumentEngine)
  ForgeMind.Speedy\                    # Format pakowania SPK
UEProject\
  ForgeMind_5_0\                       # Projekt przykładowy UE (zgodny z 5.0–5.8)
tests\
  ForgeMind.PublicTests\               # Publiczne testy jednostkowe (SPK / dane skanowania)
  ForgeMind.SpkTool\                   # Wiersz poleceń odczytu SPK / arbitrażu rozwiązywania nazw (odwołuje się do Commercial\ForgeMind.Dsl, brak możliwości samodzielnej budowy w publicznym wycinku)
  ForgeMindServerTest\                 # Testy integracyjne serwera (wymagają edytora UE)
```

> Uwaga: plik rozwiązania w bieżącym repozytorium deweloperskim (`ForgeMind.sln`) zawiera odwołania do projektów Commercial (np. `Commercial\ForgeMindLicenseGenerator`, `Commercial\ForgeMindLicenseServer`); publiczne wydanie **nie zawiera katalogu `Commercial/`**, dlatego użytkownicy OpenSource powinni budować projekty publiczne pojedynczo (patrz §3) i nie uruchamiać bezpośrednio `dotnet build ForgeMind.sln`.

## 2. Granice open source

- **OpenSource\**: w całości open source (Apache-2.0), główny obszar współtworzenia.
- **UEProject\**: projekt przykładowy jest open source, ale przy eksporcie wycinka wyłączane są binarne zasoby `*.uasset` (w Content pozostają wyłącznie tekstowe zasoby, np. mapy, oraz szkielet katalogów).
- **tests\**: open source, a współtworzenie wymaga dołączonych testów.
- **Commercial nie występuje w publicznym repozytorium**: tłumacz domenowy DSL, licencjonowanie komercyjne itp. nie pojawiają się w wycinku; kod open source nie może odwoływać się do typów modułów komercyjnych.
- Przy eksporcie automatycznie wyłączane są artefakty budowania i katalogi tymczasowe, takie jak `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache`; oznaczenia licencji w nagłówkach plików są przy eksporcie jednolicie zastępowane licencją Apache-2.0.

## 3. Budowanie

```powershell
# Budowanie pojedynczo (nie buduj bezpośrednio całego sln, patrz wyżej)
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# Projekty wtyczek (po zbudowaniu umieść artefakt + plik .manifest.json o tej samej nazwie w katalogu plugins hosta)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# Narzędzia wiersza poleceń (nie są wtyczkami, nie umieszczaj ich w katalogu plugins)
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

`ForgeMind.Candela` zależy od `ForgeMind.Candela.Core` (przy budowaniu jest automatycznie kompilowana jako odwołanie projektowe); `tests\ForgeMind.SpkTool` odwołuje się do `Commercial\ForgeMind.Dsl`, ale w publicznym wycinku brak tego projektu komercyjnego, więc **nie można** go używać jako celu budowania publicznego współtworzenia.

Host ładuje wtyczki z `<katalog hosta>\plugins\` (można nadpisać zmienną środowiskową `FORGEMIND_PLUGINS_DIR`); pakiet wtyczki = główna biblioteka DLL + plik `.manifest.json` o tej samej nazwie + zależności (patrz `development-guide.md` §3).

## 4. Zasady kodu

- Wszystkie pliki źródłowe zachowują w nagłówku oznaczenie licencji SPDX i informację o prawach autorskich (obecnie Apache-2.0).
- Przestrzenie nazw są organizowane modułowo (`ForgeMindServer.*` / `ForgeMind.*`), a kontrakty publiczne korzystają z interfejsów abstrakcyjnych, takich jak `ITool` / `IPlugin`.
- Klasy narzędzi serwera muszą dostarczać kompletny `Description` i Schema parametrów (te teksty są bezpośrednio udostępniane klientom AI).
- Kod adaptera silnika przestrzega zasad kodowania danego silnika (obecnie po stronie UE: prefiksy typów F / U / T, makro `TEXT()`, ograniczenia bezpieczeństwa wątku gry).
- Nowy kod nie może odwoływać się do żadnego modułu komercyjnego ani od niego zależeć.

## 5. Proces PR

1. Utwórz gałąź z `main`, zalecana nazwa `feat/<opis>` lub `fix/<opis>`.
2. Komunikat commita: `<typ>: <jednozdaniowy opis>`.
3. Samokontrola przed commitem:
   - zbuduj pojedynczo zgodnie z §3 i upewnij się, że wszystko przechodzi;
   - przy zmianach poleceń mostu / zachowania narzędzi odpowiednia grupa `ForgeMindServerTest` przechodzi (sposób uruchomienia w `development-guide.md` §6);
   - przy zmianach SPK / danych skanowania przechodzi `ForgeMind.PublicTests`;
   - nie wprowadzono odwołań do modułów komercyjnych;
   - zaktualizowano odpowiedni dokument w `docs\zh-CN\`.
4. Wysyłając PR, podaj: zakres zmian, podsumowanie wyników testów, czy potrzebna jest weryfikacja konkretnego modułu przez opiekuna.
5. Kluczowe punkty przeglądu opiekuna: granice open source, zgodność API, pokrycie testami.

## 6. Wymagania testowe

- Zmiany poleceń mostu / zachowania narzędzi / logiki adaptera wymagają dołączonych przypadków testowych (nowy plik `*_Tests.cs` w `tests\ForgeMindServerTest\Task\`).
- Testy integracyjne serwera wymagają środowiska edytora UE; testy czystego przetwarzania danych (SPK, skanowanie) umieszczamy w `tests\ForgeMind.PublicTests\` i nie mają one zależności od silnika.
- Przypadki muszą stabilnie przechodzić w domyślnej kolejności (fail-fast, zatrzymanie na pierwszym błędzie).

## 7. Współtworzenie dokumentacji

- Dokumentacja chińska znajduje się w `docs\zh-CN\`; treść musi być zgodna z faktami w kodzie, a niepewne punkty oznaczamy jako „do potwierdzenia”.
- Zmieniając publiczną listę narzędzi, zaktualizuj także `tools-reference.md`.
- Możliwości komercyjne (składnia DSL, mechanizmy licencjonowania) są w dokumentacji tylko zarysowane, bez ujawniania szczegółów wewnętrznych.

## 8. Kodeks postępowania

- Szanuj dotychczasowe decyzje projektowe (protokół mostu, kontrakty narzędzi, format SPK); istotne zmiany najpierw poddaj dyskusji.
- Nie deprecjonuj publicznie konkurencji; treści promocyjne podlegają zasadom z `promo.md`.
