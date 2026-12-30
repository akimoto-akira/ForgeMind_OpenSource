# Dokumentacja ForgeMind w języku polskim

ForgeMind — platforma sterowania silnikiem gry z interfejsem MCP: poprzez protokół MCP udostępnia klientom AI zarządzanie projektami Unreal Engine, odczyt zasobów oraz operacje uruchamiania, budowania i edytora. Obecna implementacja to UE (5.0–5.9), a projekt platformy można rozszerzyć na inne silniki.

> Ten dokument dotyczy **publicznego wycinka open source**: `OpenSource\` (host i wtyczki), `UEProject\` (projekt przykładowy), `tests\` (testy). Możliwości komercyjne (generowanie zasobów DSL, implementacja licencji komercyjnej) są tylko zarysowane i nie wchodzą w skład wydania OpenSource; OpenSource zachowuje niezbędną abstrakcję licencji oraz otwartą implementację.

## Indeks dokumentacji

| Dokument | Zawartość |
|---|---|
| [Szybki start](getting-started.md) | Wymagania środowiska, budowanie, uruchamianie, pierwsze użycie |
| [Architektura](architecture.md) | Host / wtyczki / protokół mostu / skanowanie i SPK |
| [Dokumentacja API](api-reference.md) | Protokół MCP, protokół mostu, kontrakty narzędzi |
| [Dokumentacja narzędzi](tools-reference.md) | Wszystkie narzędzia MCP i ich parametry |
| [Przewodnik dewelopera](development-guide.md) | Budowanie, debugowanie, dodawanie narzędzi / adapterów, testy |
| [Przewodnik współtworzenia](contributing.md) | Granice open source, proces PR, wymagania testowe |
| [Rozwiązywanie problemów](troubleshooting.md) | Typowe problemy i rozwiązania |
| [Plan rozwoju](roadmap.md) | Planowane kierunki |
| [Komunikacja zewnętrzna](promo.md) | Wprowadzenie do projektu i zasady komunikacji |
| [Bezpieczeństwo](security.md) | Projekt bezpieczeństwa i najlepsze praktyki |

## Przegląd zakresu open source

```
OpenSource\
  ForgeMindServer               Host MCP (4 wbudowane narzędzia + ładowanie wtyczek + most TCP)
  ForgeMind.OfflineEngineKit    Narzędzia silnika/projektu/uruchamiania/budowania/edytora (wtyczka)
  ForgeMind.Assets              Odczyt .uasset w trybie offline (wtyczka)
  ForgeMind.Knowledge           Wyszukiwanie wiedzy (wtyczka)
  ForgeMind.Candela             Wejście lokalnego modelu tłumaczenia Candela (wtyczka, tylko CPU)
  ForgeMind.Candela.Core        Wspólny rdzeń Candela (tokenizator BPE, magazyn korpusu, format pakietu modelu, wykrywanie funkcji CPU)
  ForgeMind.Scan.Abstractions   Dane skanowania i abstrakcja Provider
  ForgeMind.Scan                Odczyt i pakowanie SPK
  ForgeMind.Scan.Unreal         Implementacja skanowania Unreal Engine
  ForgeMind.EngineScanner       Samodzielne CLI skanowania, bezpośredni zapis .spk
  ForgeMind.Speedy              Infrastruktura niskopoziomowa SPK
UEProject\ForgeMind_5_0         Przykładowy projekt UE (5.0–5.9)
tests\                          Wspólne testy jednostkowe + testy integracyjne serwera
```

## Licencja

Treści wydania OpenSource są objęte licencją Apache-2.0. Moduły Commercial nie wchodzą w skład wydania OpenSource i są udostępniane na podstawie odrębnej licencji komercyjnej.
