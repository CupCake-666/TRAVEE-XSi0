# Trecerea jocului X și 0 pe VR (TRAVEE)

Ghidul de bază: „Dezvoltarea de exerciții prin joc pentru platforma TRAVEE” (echipa TRAVEE). Lucrul se face
pe ramura git **`vr`**; varianta de desktop rămâne neschimbată pe `main` și continuă să meargă și pe `vr`.

## Ce cere platforma (pe scurt)

- **Casca:** Meta Quest 2 / 3, aplicație Android (`.apk`), mâinile urmărite de cască (fără controlere).
- **Pachetul `com.travee.activity`** (registrul TRAVEE, `http://portal.acs.pub.ro:8081`): aduce Meta XR SDK,
  OpenXR, Newtonsoft.Json și uneltele din meniul **TRAVEE** al editorului.
- **Numele pachetului aplicației:** `com.travee.exercises.xsi0` (ales; nu se mai schimbă după ce jocul e
  adăugat în platformă).
- **Componenta `SessionContainer`** (derivată din `SessionContainerBase`) pe un obiect din scena de pornire:
  primește parametrii și comenzile terapeutului și trimite rezultatul.
- **Documentul JSON cu parametrii** (`XSi0Parameters.json`), din care platforma web își construiește
  interfața pentru terapeut. Se trimite echipei TRAVEE.
- **Două contexte:** *clinic* (terapeutul pornește/oprește jocul din platforma web) și *acasă* (pacientul
  singur, după o prescripție; panourile se aleg cu privirea).

## Pașii

| # | Pas | Stare |
|---|---|---|
| 1 | Ramura `vr`, registrul TRAVEE și pachetul `com.travee.activity` 0.0.2 instalate | **făcut** |
| 2 | Legătura cu platforma: `SessionContainer`, controllere clinic / acasă, rezultate, JSON | **făcut** (compilează) |
| 3 | Configurarea proiectului pentru Quest: **TRAVEE > Setup Project → Apply All** (OpenXR + Meta, Android, IL2CPP/ARM64, API 32–34, urmărirea mâinilor), numele pachetului | **făcut** |
| 4 | Scena VR: `OVRCameraRig` cu mâini (în locul camerei de desktop), obiectul `SessionContainer` cu cele două controllere, panourile de final din pachet | de făcut |
| 5 | Atingerea căsuțelor cu degetul (o sursă nouă `ICellInputSource`, din vârful arătătorului, doar mâna aleasă) | de făcut |
| 6 | Interfața în VR: textele (nivel, al cui e rândul, rezultat) pe un Canvas în lume, nu pe ecran; meniul jocului dispare (îl înlocuiește platforma) | de făcut |
| 7 | Probă în editor cu **TRAVEE > Control Panel (Editor)** (fără cască): Start Game / Stop Game, rezultatul | de făcut |
| 8 | Build `.apk` și probă pe cască (de tine) | de făcut |
| 9 | Trimiterea către echipa TRAVEE: numele jocului, `com.travee.exercises.xsi0`, `XSi0Parameters.json`, cheile de date (deocamdată niciuna) | de făcut |

## Pasul 2 – ce s-a făcut

Totul e în `Assets/Scripts/VR` (assembly separat, `Travee.TicTacToe.VR`), ca restul jocului să nu depindă de
pachetul TRAVEE.

| Fișier | Rol |
|---|---|
| `SessionContainer.cs` | componenta cerută de platformă (structura din exemplul „Example Game” al pachetului) |
| `ClinicalUseController.cs` | context clinic: între „Start Game” și „Stop Game” se joacă meciuri unul după altul; fiecare meci terminat e trimis ca sesiune de joc și ca notiță în „Activity Notes” |
| `HomeUseController.cs` | acasă: o iterație = `IterationCount` meciuri; apoi panoul de final al pachetului (continuă / ieși) |
| `XSi0SessionData.cs` | parametrii primiți (`InputData`) și rezultatul unui meci (`GameSessionOutputData`) |
| `XSi0GameLink.cs` | aplică parametrii în joc: nivel, mână, peisaj, partea personajului, înălțimea și distanța tablei |
| `XSi0Parameters.json` | parametrii pentru platforma web (vezi mai jos) |

În joc (folosite doar de stratul VR; desktopul se comportă la fel ca înainte):
- `GameController`: `StartMatch(nivel)`, `StopMatch()`, `SetAffectedSide()`, `ExternallyDriven` (meniul nu
  mai apare) și evenimentul `MatchEnded`, cu raportul meciului (rezultat, mutări, mutări pe partea
  afectată, timp mediu de reacție, momentele de început și sfârșit);
- `Room3D.MoveBoard()` și `OpponentCharacter.AdaptToBoard()` / `SetPlacement()`: mută tabla și potrivește
  personajul la noua ei înălțime.

### Parametrii din platformă

| Parametru | Tip | Implicit | Se poate schimba în timpul jocului |
|---|---|---|---|
| `BodySide` (Mână) | listă: stânga / dreapta | stânga | nu (doar între sesiuni) |
| `IterationCount` (doar acasă) | 1–20 jocuri | 3 | – |
| `Nivel` | listă: 1–4 | 1 | da (de la meciul următor) |
| `Peisaj` | listă: pădure / munte / plajă | pădure | da |
| `PartePersonaj` | listă: partea afectată / sănătoasă | afectată | da |
| `InaltimeTabla` | 60–160 cm | 120 | nu |
| `DistantaTabla` | 30–120 cm | 60 | nu |

Distanța implicită e 60 cm (nu 90, ca pe desktop): în VR pacientul atinge tabla cu mâna, deci trebuie să fie
la lungimea brațului. Valorile se reglează pentru fiecare pacient de către terapeut.

### Rezultatul trimis (pentru fiecare meci)

Momentele de început și sfârșit și mâna (din pachet), plus: `Nivel`, `PacientCastigat`, `Remiza`,
`AICastigat`, `PacientaIncepe`, `MutariPacient`, `MutariPeParteaAfectata`, `TimpMediuReactieMs`.

### Verificat

- proiectul compilează cu pachetul TRAVEE, inclusiv stratul VR;
- scena de desktop pornește și joacă un meci complet cu pachetul instalat (sistemele TRAVEE doar avertizează
  că nu găsesc `OVRCameraRig`), iar raportul meciului e corect;
- testele AI (8) trec.

**Neverificat încă:** legătura cu platforma rulează abia după pasul 4 (scena VR cu `SessionContainer`).

## Pasul 3 – ce s-a făcut

Toate punctele din **TRAVEE > Setup Project** sunt bifate (aplicate cu „Apply All”), plus numele:

| Setare | Valoare |
|---|---|
| Ținta activă a editorului | Android |
| Numele afișat pe cască | `X și 0` |
| Numele pachetului (Android) | `com.travee.exercises.xsi0` |
| Versiunea | `0.1.0` |
| Android API | minim 32, țintă 34 |
| Compilare | IL2CPP, ARM64 |
| XR | OpenXR, cu funcțiile Meta (Quest), pentru Android (și pentru Windows, ca proba din editor) |
| Urmărirea mâinilor | activată (`OculusProjectConfig`, manifestul Android din `Assets/Plugins/Android`) |

Varianta de desktop merge în continuare (meniul, meciul, testele AI: 8/8).

**De știut – Unity se închidea brusc la pornire.** Când ținta e Android, Unity pornește `adb.exe`, care
rămâne deschis după ce închizi editorul și ține blocat un fișier al bibliotecii Meta
(`%TEMP%\cache\TRiMSchema.json`). La următoarea pornire, biblioteca Meta (OVRPlugin) nu-l poate șterge și
editorul se închide, imediat după linia `Telemetry_Init: calling startSession` din `Editor.log`.
`Assets/Scripts/Editor/AdbCleanupOnQuit.cs` oprește acum `adb` la închiderea editorului (și o dată la
pornire). Dacă totuși se întâmplă, rulează înainte de a deschide Unity:

```
<folderul Unity>\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe kill-server
```

**Rămas pentru pasul 4:** cu ținta Android, scena de desktop se vede greșit în editor (obiecte negre).
Scena VR se face oricum separat, cu setările pentru Quest, deci se verifică acolo.
