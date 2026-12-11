# Isabelle w Microsoft Store i podpis cyfrowy

## Podpis cyfrowy (bez ostrzeżenia „Nieznany wydawca”)

1. Kup certyfikat do podpisywania kodu (Code Signing) – np. Certum „Open Source Code Signing” (tani dla projektów open source), Sectigo albo SSL.com.
2. Zapisz go jako `keys\codesign.pfx` (folder `keys` nigdy nie trafia na GitHuba).
3. Ustaw hasło w zmiennej środowiskowej: `setx ISABELLE_SIGN_PASS "twoje-haslo"`.
4. Zainstaluj Windows SDK (zawiera `signtool.exe`).
5. Uruchom `build_installer.bat` – podpisze `Isabelle-Setup.exe` sam. Bez certyfikatu ten krok jest pomijany.

> Uwaga: certyfikaty wydawane od 2023 r. są zwykle na tokenie USB albo w chmurze. Wtedy zamiast pliku `.pfx`
> podpisuje się przez narzędzie dostawcy (np. SimplySign od Certum) – skrypt można łatwo dostosować.

## Microsoft Store

1. Załóż konto deweloperskie w Partner Center (konto indywidualne, jednorazowa opłata).
2. Zarezerwuj nazwę „Isabelle”.
3. Z Partner Center (Produkt → Tożsamość produktu) przepisz do `store\AppxManifest.xml`:
   `Identity Name`, `Publisher` i `PublisherDisplayName`.
4. Uruchom `store\build_msix.bat` – powstanie `store\Isabelle.msix`.
5. Wyślij plik w Partner Center. Store podpisuje pakiet sam, więc certyfikat nie jest tu potrzebny.

Wersja ze Store aktualizuje się przez Store – Isabelle wykrywa to sama i wyłącza własne aktualizacje.
