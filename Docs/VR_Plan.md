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
| 5 | Atingerea căsuțelor cu mâna: orice parte a ei (degete, palmă, pumn, încheietură), doar mâna aleasă | **făcut** |
| 6 | Interfața în VR: textele (nivel, al cui e rândul, rezultat) pe un Canvas în lume, nu pe ecran; meniul jocului dispare (îl înlocuiește platforma) | **făcut** |
| 7 | Probă în editor cu **TRAVEE > Control Panel (Editor)** (fără cască): Start Game / Stop Game, rezultatul | **făcut** |
| 8 | Build `.apk` și probă pe cască (de tine) | **build făcut**; proba pe cască: de făcut |
| 9 | Trimiterea către echipa TRAVEE: numele jocului, `com.travee.exercises.xsi0`, `XSi0Parameters.json`, cheile de date (niciuna) | **fișier pregătit** (`Docs/TRAVEE`); de trimis |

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
| `BodySide` (Mână) | listă: stânga / dreapta / oricare (ambele mâini) | stânga | nu (doar între sesiuni) |
| `IterationCount` (doar acasă) | 1–20 jocuri | 3 | – |
| `Nivel` | listă: 1–4 | 1 | da (de la meciul următor) |
| `Peisaj` | listă: aleatoriu / pădure / munte / plajă | aleatoriu | da |
| `InaltimeTabla` | 60–160 cm | 120 | nu |
| `DistantaTabla` | 30–120 cm | 45 | nu |

Personajul stă mereu pe partea mâinii afectate (la „oricare”: în dreapta). Fiecare nivel are personajul lui (nivelul 1: Ch19; nivelurile 2–4: `Assets/Art/Character/Niveluri/Nivel2–4.fbx`, legate în `OpponentCharacter` > „Level Models”); personajul se schimbă la începutul meciului, în timpul aruncării monedei, iar animațiile sunt aceleași (retargeting Humanoid). În VR, deasupra tablei apare doar al cui e rândul („Rândul tău” / „Rândul adversarului”).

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

Scena VR, `Assets/Scenes/Tic Tac Toe.unity`, se creează (sau se completează, dacă există) din meniul
**TRAVEE > Creează scena VR (Quest)**. Pornește de la o copie a scenei 3D de desktop, deci peisajul, tabla,
personajul și interfața rămân cum le-ai aranjat, apoi adaugă:

| Obiect | Rol |
|---|---|
| `OVRCameraRig` | capul și mâinile pacientului, urmărite de cască (originea = podeaua sub pacient, pacientul privește spre tablă) |
| `ManaStanga` / `ManaDreapta` | mâinile urmărite (model + schelet), sub ancorele mâinilor; din ele se va lua vârful arătătorului la pasul 5 |
| `EditorHeadHeight` (pe `OVRCameraRig`) | `OVRCameraRig` stă în scenă la (0; 1,2 m; 0) = ochii pacientului așezat; recentrarea TRAVEE (`PatientRecenterSystem`, la pornire, automat și la „Recenter Patient”) aduce ochii pacientului exact acolo. Componenta doar ridică rig-ul dacă a rămas la podea |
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

## Pasul 5 – atingerea căsuțelor cu mâna

Căsuța se alege atingând-o cu **orice parte a mâinii**: vârful unui deget, palma, pumnul sau încheietura.
Pacienții care își mișcă brațul și mâna, dar nu și degetele, pot juca la fel. Componenta e
`HandTouchInput`, pe obiectul `AtingereMana` din scena VR (adăugat de același meniu).

Cum funcționează:
- se folosesc toate articulațiile mâinii urmărite de cască (cele 26 de puncte ale scheletului Meta);
- contează doar mâna aleasă de terapeut (parametrul „Mână”); cealaltă e ignorată;
- când mâna se apropie de tablă (sub 12 cm), căsuța din dreptul ei se colorează galben, ca la mouse;
- căsuța e aleasă când mâna o atinge (sub 2,5 cm de fața ei, sau a trecut prin tablă, cel mult 15 cm) și
  stă pe ea 0,2 secunde;
- pentru următoarea alegere mâna trebuie să se ridice întâi de pe tablă, ca să nu se aleagă căsuțe „din mers”;
- dacă mâna atinge două căsuțe deodată (palma între ele), câștigă cea în care a intrat mai adânc;
- o căsuță ocupată nu se poate alege.

Distanțele și timpul se pot regla în Inspector, pe `AtingereMana`, după pacienți. Mouse-ul merge în continuare
în editor, ca să poți juca și fără cască.

### Verificat (în editor, fără cască, cu mâna simulată)

- fiecare căsuță e găsită corect din poziția mâinii;
- mâna doar apropiată (8 cm) nu alege nimic;
- un pumn (puncte împrăștiate ±4 cm) pe căsuța din mijloc o alege, iar piesa apare;
- fără ridicarea mâinii, la rândul următor nu se alege nimic; după ridicare, un singur deget alege căsuța;
- cu palma între două căsuțe, câștigă cea atinsă mai adânc;
- parametrul „Mână” = dreapta trece atingerea pe mâna dreaptă.

**Neverificat încă:** pe cască, cu mâini reale (poziția exactă a articulațiilor, cât de bine e urmărit un pumn).
Pragurile se reglează după proba pe cască.

## Pasul 6 – interfața în VR

În cască nu există „ecran”, deci interfața (Canvas-ul `Interfata`) trece **în lume**, iar fiecare ecran devine
un panou așezat ca pe desktop, întors mereu spre capul pacientului:

| Ecran | În VR |
|---|---|
| Jocul (nivelul, cine e X și 0, al cui e rândul) | lângă colțul de sus al tablei, **fără fundal**, ca textele din colțul ecranului pe desktop; texte albe cu contur negru, ca la monedă |
| Rezultatul | lângă tablă, la mijloc, **fără fundal** (ca cardul din dreapta pe desktop); texte albe cu contur negru, ca la monedă (titlul nu mai e colorat după rezultat) |
| Aruncarea monedei | ca pe desktop, „pe tot ecranul”: moneda mare, lipită de privire (se mișcă odată cu capul), apoi dispare după aruncare; **fără fundal** (lumea se vede prin el), cu texte albe cu contur negru, ca să se citească peste orice peisaj |
| Meniul | nu apare: meciurile le pornește platforma |

Butoanele („Meniu”, „Joacă din nou”, „Alege alt nivel”) și indiciul pentru mouse sunt ascunse.

Panourile laterale stau implicit în partea opusă personajului (ca să nu-l acopere); cu personajul pe stânga
(partea afectată = stânga), ele sunt în dreapta, ca pe desktop. Partea, distanțele și lățimea ecranului cu
moneda se reglează pe `Interfata` > `VRInfoPanel`. Panourile urmează tabla dacă terapeutul îi schimbă înălțimea
sau distanța. Aranjarea o face același meniu (**TRAVEE > Creează scena VR (Quest)**); la rulare,
`VRInfoPanel` le ține pozițiile.

Ecranul monedei e desenat peste tot restul: tabla e transparentă și altfel s-ar fi desenat peste el.

### Verificat (în editor, fără cască, cu mâna simulată)

- un meci întreg, cu capturi din „capul” pacientului: moneda acoperă tot câmpul vizual (și cu capul întors
  într-o parte) și dispare la începutul meciului;
  textele jocului apar în dreapta-sus, iar rezultatul în dreapta, cu linia câștigătoare vizibilă pe tablă.

**Neverificat încă:** pe cască (unghiul panourilor laterale și cât de bine se citesc textele fără fundal
peste copaci sau cer).

## Pasul 7 – proba cu platforma (Control Panel, în editor)

În editor, pachetul TRAVEE ține locul platformei: **TRAVEE > Control Panel (Editor)** pornește scena cu
parametrii aleși și primește, printr-un „canal” al editorului, evenimentele, notițele și rezultatul jocului.
Am rulat drumul complet al platformei prin aceleași interfețe ale pachetului (pornirea o face componenta
pachetului care o face și la Play în editor), cu mâna simulată.

### Clinic

| Pas | Ce s-a întâmplat |
|---|---|
| Pornire (parametrii impliciți din `XSi0Parameters.json`) | jocul primește parametrii; tabla se mută la 60 cm; evenimentul `onNoGameIsPlaying` (deci în platformă apare „Start Game”) |
| **Start Game** | evenimentul `onGameIsPlaying` („Stop Game” apare); notița „Start sesiune de joc. Nivel 1, mâna stângă.”; începe meciul |
| Meci terminat | notița „Meci terminat (nivel 1): pacientul a câștigat. Mutări pacient: …, pe partea afectată: …, timp mediu de reacție: … ms.”; după pauză începe alt meci |
| Parametri schimbați în timpul jocului (nivel 3, plajă, personajul pe partea sănătoasă) | peisajul devine plajă imediat, personajul trece pe partea cealaltă, următorul meci e la nivelul 3 |
| **Stop Game** | meciul neterminat se oprește (nu intră în rezultat), apare panoul de final, `onNoGameIsPlaying`, notița cu durata |
| **Stop Activity** | rezultatul trimis platformei (mai jos) |

Rezultatul (câte un element pentru fiecare meci terminat):

```json
{"GameSessions":[{"Nivel":1,"PacientCastigat":true,"Remiza":false,"AICastigat":false,"PacientaIncepe":true,
  "MutariPacient":5,"MutariPeParteaAfectata":2,"TimpMediuReactieMs":200,
  "StartTime":"…","FinishTime":"…","BodySide":"BODY_SIDE_LEFT"}]}
```

### Acasă (`IterationCount` = 2)

- se joacă 2 meciuri unul după altul, apoi platforma e anunțată că s-a terminat o iterație și apare panoul de final;
- „Continuă” pornește o iterație nouă; „Ieși” trimite rezultatul (cu ambele meciuri și numărul de iterații).

### Ce am reparat la probă

- „Continuă” (acasă), primit înainte de parametri, dădea eroare; acum e ignorat cu un avertisment, ca „Start Game”.
- Notița de start scria mâna ca `BODY_SIDE_LEFT`; acum „mâna stângă” / „mâna dreaptă”.
- Jocul scrie în consolă parametrii primiți (`[TRAVEE] OnInit: …`, `OnUpdate`, `OnInitHomeUse`), ca să se vadă ce a
  trimis platforma. Platforma trimite valorile ca text (`"Nivel":"2"`), iar jocul le citește corect.

### De știut

- Când apare panoul de final, consola arată eroarea „There must be at most one PointableCanvasModule in the
  scene”. Vine din pachetul TRAVEE: panourile de final (luate din exemplul pachetului) au fiecare câte un
  `PointableCanvasModule`, iar sistemele pe care pachetul le adaugă singur în scenă (`UILockPanel`,
  `AutoRecenterPatientPanel`) mai aduc unul. Fluxul nu e afectat (panoul apare, „Continuă” / „Ieși” merg), iar
  eroarea e o verificare care apare doar în editor și în build-urile de dezvoltare. Merită întrebată echipa TRAVEE
  dacă apare și la „Example Game”.

### Cum încerci tu (în Unity)

1. Deschide `Assets/Scenes/Tic Tac Toe.unity`.
2. **TRAVEE > Control Panel (Editor)**: alege contextul (Clinical Use / Home Use) și valorile parametrilor.
3. Apasă Play. Jocul pornește cu parametrii aleși (vezi `[TRAVEE] OnInit` în consolă).
4. În fereastra Control Panel: **Start Game**, apoi joacă cu mouse-ul (click pe căsuțe); schimbă nivelul sau
   peisajul cu sliderele; **Stop Game**; **Stop Activity**. Notițele, evenimentele și rezultatul apar în fereastră.

## Pasul 8 – build-ul `.apk` și proba pe cască

### Cum ajunge jocul în platformă (din ghid)

Jocul nu se încarcă direct de noi: echipa TRAVEE îl adaugă în platforma web de administrare, pe baza unui
fișier text cu numele jocului, numele pachetului (`com.travee.exercises.xsi0`), cheile de date ale pacientului
(niciuna) și JSON-ul cu parametrii (`XSi0Parameters.json`). Pe cască, jocul îl pornește aplicația lor,
**TraveeMDM**, care îi trimite parametrii; meciurile încep la „Start Game” din platforma web. Cum se predă
`.apk`-ul nu scrie în ghid: se întreabă echipa (pasul 9).

### Modul de probă (fără platformă)

Instalat direct pe o cască, fără TraveeMDM, jocul ar aștepta la nesfârșit parametrii și „Start Game”. De aceea,
pe obiectul `SessionContainer` e componenta `StandaloneTestMode`: dacă în 5 secunde platforma nu a pornit
exercițiul, jocul pornește singur cu parametrii de probă (mâna stângă, nivel 1, pădure, tabla la 120 cm
înălțime și 45 cm distanță; se schimbă din Inspector) și meciurile se joacă unul după altul.
Merge **doar în build-urile de dezvoltare** (Development Build). În build-ul pentru platformă nu face nimic, iar
în editor jocul îl pornește Control Panel-ul.

### Build-ul

- **TRAVEE > Build .apk de probă (Quest)**: build de dezvoltare al scenei VR, în `Builds/XSi0-proba.apk`
  (folderul `Builds` nu intră în git).
- Pentru platforma TRAVEE: build-ul normal, fără Development Build (File > Build Profiles > Android).
- La fiecare build, pachetul TRAVEE crește singur versiunea (`0.1.<n>b`, Bundle Version Code + 1).

### Instalarea pe o cască Quest (pentru probă)

1. Pe cască: modul dezvoltator activat (din aplicația Meta Horizon de pe telefon, contul cu cont de dezvoltator).
2. Pe calculator: **Meta Quest Developer Hub** (gratuit, de la Meta); conectezi casca prin cablu USB și accepți
   pe cască „Allow USB debugging”.
3. În Developer Hub: Device Manager → Apps → Install APK → alegi `Builds/XSi0-proba.apk`.
   (Sau, din linia de comandă: `adb install -r Builds/XSi0-proba.apk`.)
4. Pe cască: Library → Unknown Sources → „X și 0”.
5. Stai pe scaun, privește înainte; după ~5 secunde pornește moneda, apoi meciul. Joci atingând căsuțele cu
   mâna stângă (fără controlere: mâinile sunt urmărite de cască).

### Ce merită urmărit pe cască

- tabla: la 45 cm și la înălțimea ochilor e bine, sau trebuie altă poziție implicită?
- atingerea cu mâna: se alege căsuța ușor, cu palma / pumnul / degetul? se aleg căsuțe din greșeală?
  (pragurile se reglează pe `AtingereMana`: 2,5 cm atingere, 12 cm evidențiere, 0,2 s);
- panourile cu texte (dreapta): se citesc? unghiul e confortabil?
- moneda: acoperă tot câmpul vizual?
- personajul: mișcarea mâinii lui spre tablă, de aproape;
- fluiditatea (fără sacadări) în toate cele trei peisaje.

### Proba în Meta XR Simulator (fără cască)

Meta XR Simulator (instalat în `E:\MetaXRSimulator`) imită o cască Quest 3 pe calculator: Unity rulează jocul
prin el ca pe o cască reală (OpenXR), cu capul și mâinile simulate.

Verificat automat (scena VR, Play în editor prin simulator):
- sesiunea VR pornește („SystemHeadset Meta_Link_Quest_3”), imaginea e stereo, capul e urmărit;
- mâinile urmărite (OpenXR Hand) apar și au încredere mare;
- **atingerea cu mâna reală a simulatorului**: mâna stângă adusă pe o căsuță o evidențiază și o alege, iar jocul pune
  piesa – tot lanțul de la urmărirea mâinii la mutare.

Reparat la această probă:
- **înălțimea capului**: `EditorHeadHeight` ridica capul cu 1,2 m dacă în primul cadru casca nu era încă activă
  (pe o cască reală, capul ar fi ajuns la ~2,4 m). Acum ridică doar cât timp nu rulează nicio cască și revine la 0
  imediat ce casca pornește;
- **tabla**: cât timp rulează o cască, mouse-ul nu mai evidențiază și nu mai alege căsuțe (în simulator mouse-ul
  mișcă privirea), iar mâna are prioritate la evidențiere.

Cum o încerci tu:
1. Rulează o dată, ca administrator, `E:\MetaXRSimulator\activate_simulator.ps1` (face simulatorul runtime-ul
   OpenXR al calculatorului; `deactivate_simulator.ps1` îl scoate).
2. În Unity, deschide `Tic Tac Toe`, apasă Play (Control Panel-ul pornește sesiunea; apasă **Start Game**).
3. Se deschide fereastra simulatorului: din panoul lui de intrare alegi mâinile în loc de controlere
   (tastele `[` / `]` schimbă tipul de intrare), apoi le miști cu tastatura și mouse-ul (W/A/S/D/R/F, săgeți).
4. Capul simulatorului e la 1,70 m (în picioare); pacientul stă pe scaun, deci tabla pare mai jos decât pe cască.

### Panoul de final (al pachetului TRAVEE)

La „Stop Game” (clinic) și la sfârșitul unei iterații (acasă), pachetul arată panoul lui de final. Textul lui
implicit („Felicitări! Ai cules tot!”) era cel al jocului cu fructe din pachet; acum jocul pune socoteala sesiunii:

- clinic: „Gata, jocul s-a încheiat!” și, dedesubt, „Meciuri: 3 · Câștigate: 2 · Remize: 1 · Pierdute: 0”;
- acasă: „Bravo, ai terminat!” și cifrele iterației.

Panoul stă puțin în spatele tablei, așa că, cât e afișat, tabla se ascunde; revine la meciul următor.

## Pasul 9 – fișierul pentru echipa TRAVEE

În `Docs/TRAVEE`:
- `XSi0_Informatii_TRAVEE.txt` – cele 4 informații cerute de ghid (numele jocului, numele pachetului, cheile de date
  – niciuna –, JSON-ul cu parametrii, în anexă), plus o descriere scurtă a jocului, a rezultatului trimis și a
  notițelor, și două întrebări: cum se predă `.apk`-ul și eroarea `PointableCanvasModule`;
- `XSi0Parameters.json` – copia documentului din `Assets/Scripts/VR`. Dacă se schimbă parametrii, se copiază din nou
  (și anexa din fișierul text).
