# Trein Snake

Een Snake-spel waarin een gele trein in NS-stijl over het veld rijdt en logo's opeet. Bij elk logo komt er een wagon bij.

- **Tijd** en het aantal **opgegeten logo's** staan in de bovenbalk.
- Het spel versnelt nooit vanzelf: de snelheid stel je in met de **slider** (1 t/m 10), ook tijdens het spel.

## Besturing

| Toets | Actie |
|---|---|
| Pijltjes / WASD | Sturen (de eerste druk laat de trein vertrekken) |
| Spatie / P | Pauze |
| Enter / R / F2 | Nieuw spel |

## Bouwen

Er is niets extra's nodig: de C#-compiler van .NET Framework 4 zit standaard in Windows.

```powershell
.\build.ps1
```

Daarna staat het spel in `dist\TreinSnake.exe`. Dubbelklik erop om te spelen.

Het NS-logo in het spel is een eigen, vereenvoudigde tekening en niet het officiële logo.
