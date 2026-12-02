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
| 4 | Scena VR: `OVRCameraRig` cu mâini (în locul camerei de desktop), obiectul `SessionContainer` cu cele două controllere, panourile de final din pachet | **făcut** |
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

## Pasul 4 – ce s-a făcut

Scena VR, `Assets/Scenes/XSi0_VR.unity`, se creează (sau se completează, dacă există) din meniul
**TRAVEE > Creează scena VR (Quest)**. Pornește de la o copie a scenei 3D de desktop, deci peisajul, tabla,
personajul și interfața rămân cum le-ai aranjat, apoi adaugă:

| Obiect | Rol |
|---|---|
| `OVRCameraRig` | capul și mâinile pacientului, urmărite de cască (originea = podeaua sub pacient, pacientul privește spre tablă) |
| `ManaStanga` / `ManaDreapta` | mâinile urmărite (model + schelet), sub ancorele mâinilor; din ele se va lua vârful arătătorului la pasul 5 |
| `EditorHeadHeight` (pe `OVRCameraRig`) | fără cască (Play în editor) ridică capul la 1,2 m; pe cască nu face nimic |
| `SessionContainer` | componenta cerută de platformă, cu `ClinicalUseController` și `HomeUseController` legate |
| `FinishExercisePanelsContainer` | panourile de final (clinică / acasă), copiate din exemplul pachetului |

Camera de desktop și `EventSystem`-ul pentru mouse sunt scoase. Pe obiectul `XSi0` e bifat **Mod VR**:
jocul nu mută camera și nu arată meniul, iar meciurile le pornește platforma. Scena VR e prima (și singura
bifată) în Build Settings, deci ea intră în `.apk`. Pentru un build de desktop de pe ramura `vr` trebuie bifată
din nou `XSi0_3D` (pe `main` nu s-a schimbat nimic).

### Verificat (Play în editor, fără cască, ținta Android)

- scena pornește fără erori, capul e la 1,2 m, meniul jocului nu apare;
- `SessionContainer` primește parametrii (cei impliciți din `XSi0Parameters.json`), iar tabla se mută la
  60 cm în fața pacientului;
- la „Start Game” începe un meci (aruncarea monedei, apoi rândul jucătorilor);
- imaginea arată corect și cu ținta Android: obiectele negre și solul albastru de mai devreme veneau de la camera
  care stătea la nivelul podelei, nu de la setările pentru Android.

**Încă nu merge în VR (pașii următori):** căsuțele nu se pot atinge cu degetul (pasul 5), iar textele jocului
(al cui e rândul, rezultatul) sunt pe ecran, nu în lume, deci nu se văd în cască (pasul 6).
