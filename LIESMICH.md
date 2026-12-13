# Musikorganizer – Version 0.1

Eine schlanke Windows-Musikbibliothek für die eigene DJ-Planung: liest deine Musikordner
(PC, USB-Festplatte, NAS) und – falls vorhanden – die iTunes-Bibliothek **nur lesend**, zeigt
BPM, Key und Energy (von Mixed In Key), und hilft dir, eigene Set-Playlists zu bauen und anzuhören.

**iTunes ist nicht nötig.** Wer kein iTunes hat, nimmt einfach „Dieser PC“ (Abschnitt 5b).

---

## 0. Ohne Visual Studio starten (auch zum Weitergeben)

In `Musikorganizer-Windows.zip` steckt eine einzelne Datei **`Musikorganizer.exe`**.
Entpacken, z. B. nach `Dokumente\Programme`, und doppelklicken. Fertig, keine Installation und kein
.NET nötig. Diese Datei kannst du einfach weitergeben (USB-Stick, Cloud). Jeder hat seine eigenen
Playlists, denn sie liegen pro Windows-Benutzer unter `%AppData%`.

> Beim ersten Start warnt Windows evtl. mit „Der Computer wurde durch Windows geschützt“, weil das Programm
> nicht von einer bekannten Firma signiert ist. Dann auf **„Weitere Informationen“ › „Trotzdem ausführen“**.

---

## 1. Starten in Visual Studio

1. **Visual Studio 2022** (ab Version 17.8) oder neuer öffnen.
   Im Visual Studio Installer muss die Arbeitslast **„.NET-Desktopentwicklung“** installiert sein.
2. `Musikorganizer.sln` öffnen.
3. **F5** drücken (oder oben auf den grünen Pfeil „Starten“).
   Beim ersten Mal lädt Visual Studio automatisch die Pakete *NAudio* (Abspielen) und *TagLib#*
   (Tags aus MP3/FLAC lesen) herunter (Internet nötig).

> Läuft auf Windows 10 und Windows 11, auf dem Lenovo Yoga genauso wie auf dem Gaming-PC.

---

## 2. Die iTunes-XML bereitstellen (nur wenn du iTunes nutzt)

In iTunes: **Bearbeiten › Einstellungen › Erweitert** →
Haken bei **„iTunes-Library-XML-Datei für andere Programme freigeben“**.

Die Datei heißt dann `iTunes Library.xml` (oder `iTunes Music Library.xml`) und liegt meist unter
`Musik\iTunes\`. Alternativ: **Datei › Mediathek › Mediathek exportieren …**

Im Programm oben links auf **„iTunes-XML öffnen …“** klicken. Beim nächsten Start wird sie
automatisch wieder geladen. Nach Änderungen in iTunes: **„Neu einlesen“**.

**Die XML und deine Musikdateien werden nie verändert, verschoben oder gelöscht.**

---

## 3. Mixed In Key 12 und bpm-tunes

Mixed In Key schreibt in den **Kommentar**: `BPM - Key - Energy`, z. B. `124 - 8A - 6`.
Das Programm liest daraus automatisch:

| Spalte | Quelle |
|---|---|
| BPM | aus dem Kommentar von Mixed In Key; steht dort keins, aus dem BPM-Feld von iTunes |
| Key | Camelot aus dem Kommentar (`Am` wird automatisch zu `8A`) |
| Energy | Zahl 1–10 aus dem Kommentar (auch `Energy 6` wird erkannt) |
| Kommentar | der **vollständige** Text von Mixed In Key, z. B. `124 - 8A - 6` |
| Interpret, Titel | steht dort `111 - 2B - 7 - Saint Motel`, wird nur **Saint Motel** gezeigt (Werte dienen als Ersatz) |
| Jahr, Titel, Interpret, Dauer | aus iTunes (z. B. von bpm-tunes gepflegt) |

**BPM, Key und Energy sind schreibgeschützt.** Sie kommen immer genau so, wie Mixed In Key sie in die Datei
geschrieben hat, und lassen sich im Programm nicht verändern. Soll ein Wert anders sein: den Titel in
Mixed In Key neu analysieren und danach „Neu einlesen“ bzw. den Ordner neu öffnen.

Auch der **Kommentar** ist ab Werk schreibgeschützt. Wer eigene Notizen eintragen möchte, schaltet das per
**Rechtsklick in der Titelliste › „Kommentar bearbeiten erlauben“** ein (anklicken, F2 oder lostippen, Enter).
Das wird **nur im Programm** gespeichert, nicht in iTunes und nicht in der Datei.

---

## 4. Richtwerte zum Lernen

Oben in der Leiste:

- **BPM 110–130**
- **Energy 4–10** (Energy 1–3 = zu langsam)

Das kleine **„?“** neben den Richtwerten erklärt kurz, was sie und die Markierungen in der Playlist bedeuten.

Titel außerhalb der Richtwerte werden **ausgegraut**, und die Zelle, die nicht passt
(BPM oder Energy), wird **orange** markiert. So siehst du sofort, *warum* ein Titel herausfällt.
Die Grenzen kannst du jederzeit ändern und mit dem Haken an- und ausschalten.
**„Ausgegraute ausblenden“** zeigt nur passende Titel. Gelöscht wird dabei nichts.

---

## 5. Camelot-Rad

Oben in der Leiste, neben „Neu einlesen“, ist das **Camelot-Rad** klein zu sehen.
**Ein Klick** (oder **Strg + K**) zeigt es groß im selben Fenster. Mit einem weiteren Klick
oder einem Klick daneben ist es wieder weg.

Unter dem großen Bild stehen deine Merksätze:
- **Meine BPM-Range: 110 – 130 BPM.** Der Wert kommt automatisch aus den Richtwerten oben in der Leiste.
- **BPM-Sprünge klein halten**, sonst wird es holprig. Faustregel: höchstens ca. 5 BPM pro Übergang.

---

## 5a. Seitenleiste: oben die Bibliothek, unter dem Strich deine eigenen Playlists

- **Oben („Bibliothek“, nur lesen):** **Dieser PC** (Laufwerke und Ordner), **Netzwerk & Favoriten**
  und – falls geladen – **iTunes** mit seinen Playlists und Ordnern.
- **Der Strich** trennt beide Bereiche. Du kannst ihn mit der Maus nach oben oder unten ziehen.
- **Unten:** deine eigenen **Ordner** (z. B. *DJ Club 1*) und **Set-Playlists**.

Zur Unterscheidung: **goldenes Ordnersymbol** = Ordner (offen oder zu),
**grüne Musiknote ♫** = Playlist. Ein Schloss dahinter heißt „abgeschlossen“.

**Playlists einladen:** Mit dem Knopf **„Import“** unten (oder Rechtsklick › Playlists einladen) holst du
`.m3u8`- oder `.m3u`-Dateien herein, z. B. aus Rekordbox oder von früheren Exporten. Mehrere Dateien auf
einmal gehen auch. Die Titel werden mit deiner iTunes-Bibliothek abgeglichen, damit BPM, Key und Energy
da sind. Titel, die nicht in iTunes stehen, werden trotzdem übernommen; BPM, Key und Energy liest das Programm dann
direkt aus der Musikdatei. Nicht gefundene Dateien erscheinen rot-kursiv. Eingeladen wird in den gewählten Ordner.

**Abschließen und Löschen:** Ist eine eigene Playlist oder ein eigener Ordner gewählt, stehen oben rechts die
Knöpfe **🔒 Abschließen / Freigeben** und **Löschen**. Alternativ: **Entf** in der Seitenleiste löscht
(mit Rückfrage), **F2** benennt um. Für iTunes-Playlists gibt es das bewusst nicht, sie bleiben unangetastet.

Rechtsklick auf einen eigenen Ordner oder eine Playlist:
- Neuer Ordner / Neue Playlist
- Umbenennen, Verschieben nach …, Duplizieren, Löschen
- **Abschließen** (Schloss: nichts mehr änderbar) / **Freigeben**.
  Ein abgeschlossener Ordner schützt alles, was darin liegt.
- Abspielen / Zufällig abspielen
- **Musikdateien hinzufügen …** / **Musikordner hinzufügen …** (siehe 5b)
- **Als M3U8 exportieren** (siehe Abschnitt 8)

---

## 5b. Musik ohne iTunes: Dieser PC, USB-Festplatte, NAS

Oben in der Seitenleiste steht **🖥 Dieser PC**. Darunter findest du **Musik** (deinen Windows-Musikordner)
und alle **Laufwerke**: Festplatten, USB-Sticks/-Platten und verbundene **Netzlaufwerke** (z. B. das NAS
als Laufwerk `Z:`). Über den kleinen Pfeil klappst du Ordner und Unterordner auf, wie im Explorer.

**Ordner anklicken:** Rechts erscheinen alle Musikdateien des Ordners mit Interpret, Titel, Jahr, Dauer,
**BPM, Key, Energy** und Kommentar. Das gilt auch für die Angaben von Mixed In Key und bpm-tunes.
Erkannt werden **MP3, FLAC, WAV, AIFF, M4A/AAC, OGG, Opus, WMA**.
- Oben rechts **„Mit Unterordnern“** anhaken, dann wird alles darunter auch angezeigt
  (z. B. den ganzen Ordner *House* mit allen Unterordnern).
- Beim ersten Öffnen eines großen Ordners (vor allem auf dem NAS) dauert das Lesen einen Moment, du siehst
  den Fortschritt. Danach merkt sich das Programm die Angaben und der Ordner ist sofort da.
  Ändert sich eine Datei (z. B. neu mit Mixed In Key analysiert), wird sie automatisch neu gelesen.
- Hat ein Titel keine Tags, nimmt das Programm Interpret und Titel aus dem Dateinamen
  (`Interpret - Titel.mp3`).
- Sortieren, Suche, Richtwerte (ausgegraut), Abspielen und eigene Notizen im Kommentar funktionieren genauso wie bei
  iTunes. Eigene Notizen speichert das Programm nur für sich, **die Musikdatei bleibt unverändert**.

**In eine Playlist holen** – drei Wege:
1. Titel markieren › **Rechtsklick › Zu Playlist hinzufügen**.
2. **Rechtsklick auf einen Ordner** links › *Musik dieses Ordners zu Playlist hinzufügen* (mit allen
   Unterordnern) oder *Neue Playlist mit dieser Musik …*.
3. **Aus dem Windows-Explorer ziehen:** MP3s, FLACs oder ganze Ordner auf die geöffnete Set-Playlist
   (rechts) oder auf eine Playlist in der Seitenleiste fallen lassen. In einer eigenen Playlist gibt es
   außerdem oben den Knopf **„Dateien hinzufügen …“**.

**NAS ohne Laufwerksbuchstaben:** Rechtsklick auf **⭐ Netzwerk & Favoriten** › **„Netzwerkpfad eingeben …“**,
z. B. `\\NAS\Musik` oder `\\192.168.1.20\Musik`. Der Ordner wird gemerkt und steht beim nächsten Start
wieder da. Genauso kannst du dir Ordner merken, die du oft brauchst (Rechtsklick auf einen Ordner ›
*Zu Favoriten hinzufügen*). Ist das NAS gerade aus, bleibt der Ordner einfach leer, abstürzen kann
dabei nichts.

**Liegt eine Datei auch in iTunes**, nimmt das Programm automatisch den iTunes-Titel, damit nichts doppelt ist.

> Abspielen: MP3, WAV, AIFF, M4A und FLAC spielt Windows 10/11 direkt ab. Für OGG/Opus braucht Windows ggf.
> die kostenlose Erweiterung „Web Media Extensions“ aus dem Microsoft Store.

---

## 6. Titel in deine Set-Playlists übernehmen

**Spalten:** Rechtsklick auf eine Spaltenüberschrift blendet *Jahr, Kommentar, Genre, Album* und *Pfad* ein oder aus.

**Suche** (Strg + F, oben rechts): sucht in Interpret, Titel, Album, Genre und Jahr. Mehrere Wörter grenzen ein,
z. B. `Deep House 2019`.
Album und Pfad sind ab Werk ausgeblendet, damit die Liste übersichtlich bleibt.

**Willkommen:** Solange links nichts ausgewählt ist, zeigt das Programm die drei Schritte zur ersten Playlist,
mit dem Knopf „Musikordner wählen …“.

1. Oben eine iTunes-Playlist wählen.
2. Titel markieren (mehrere mit **Strg** oder **Umschalt**).
3. **Rechtsklick › Zu Playlist hinzufügen ›** gewünschte Playlist.

Titel, die schon in der Playlist sind, werden nicht doppelt eingefügt.

In deiner eigenen Playlist:
- **Alt + ↑ / Alt + ↓**: Titel nach oben oder unten schieben
- **Entf**: aus der Playlist entfernen (die Musikdatei bleibt unberührt)

### Sortieren (in jeder Liste, auch in iTunes-Playlists)

Auf eine **Spaltenüberschrift** klicken (Titel, Interpret, BPM, Key, Energy, Jahr, Dauer …):

- **1. Klick:** aufsteigend ▲ (A→Z, 98→130, 1A→12B)
- **2. Klick:** absteigend ▼, danach wechselt es bei jedem Klick
- Der **grüne Pfeil** zeigt, wonach gerade sortiert ist.
- Titel **ohne Wert** (z. B. ohne BPM) stehen immer unten.
- Klick auf **„#“** zeigt wieder die Original-Reihenfolge bzw. deine **Set-Reihenfolge**.
- Jede Playlist merkt sich ihre eigene Sortierung.

Sortieren ändert nur die Ansicht. Deine Set-Reihenfolge und der Export bleiben, wie du sie angelegt hast.

### BPM-Sprünge (Spalte „Δ BPM“)

In deinen eigenen Playlists steht neben BPM die Spalte **Δ BPM**. Sie zeigt den Tempo-Sprung
vom vorherigen Titel zu diesem, z. B. `+3` oder `−7`.

- Sprünge **über 5 BPM** werden **rot** markiert. Dort kann der Übergang holprig werden.
- Fährst du mit der Maus über die Zelle, steht dort z. B. „BPM-Sprung von 122 auf 129 (+7)“.
- Oben in der Set-Planung steht, wie viele große Sprünge es gibt, z. B. „⚠ 2 BPM-Sprünge über 5“
  oder „✓ keine BPM-Sprünge über 5“.
- Die Sprünge gelten für deine **Set-Reihenfolge**. Ist die Liste nach einer anderen Spalte sortiert,
  bleibt die Spalte leer. Ein Klick auf **#** zeigt sie wieder.
- Tipp: Mit **Alt + ↑ / Alt + ↓** Titel verschieben, bis keine roten Sprünge mehr übrig sind.

### Energy-Sprünge (Spalte „Δ Energy“)

Neben Energy zeigt **Δ Energy** den Sprung vom vorherigen Titel, z. B. `+1` oder `−3`.

- Sprünge **über 2 Stufen** werden **rot** markiert, weil die Stimmung dort zu abrupt wechseln kann.
  Besser ist es, die Energy Schritt für Schritt aufzubauen oder abzusenken.
- Mit der Maus über der Zelle steht z. B. „Energy steigt von 4 auf 7 (+3)“.
- Oben in der Set-Planung steht „✓ keine Energy-Sprünge über 2“ oder z. B. „⚠ 1 Energy-Sprung über 2“.
- Wie bei Δ BPM gilt das nur für deine Set-Reihenfolge (Klick auf #).

### Key-Übergänge (Spalte „Key-Übergang“)

Neben der Key-Spalte zeigt **Key-Übergang** für jeden Titel, ob sein Key zum vorherigen passt.
Die Regeln kommen vom Camelot-Rad:

- **✓ grün** = passt: gleicher Key, eine Stunde vor/zurück (auch 12 ↔ 1) oder gleiche Zahl innen ↔ außen
  (z. B. `✓ 8A→9A`, `✓ 8A→8B`)
- **✗ rot** = passt harmonisch nicht (z. B. `✗ 8A→3B`)
- Mit der Maus über der Zelle siehst du die Erklärung und welche Keys gepasst hätten.
- Oben in der Set-Planung steht „✓ alle Keys passen“ oder z. B. „⚠ 2 Keys passen nicht“.
- Wie bei Δ BPM gilt das nur für deine Set-Reihenfolge (Klick auf #).

### Set-Planung

Wenn du eine eigene Playlist öffnest, siehst du oben eine Übersicht:

- **Wie viele Titel** sind drin, **wie viel Spielzeit**
- **Ziel:** Set 2 Std + Puffer 1 Std. Beides kannst du je Playlist rechts ändern, z. B. `3`, `2,5` oder `1:30`.
  Der Puffer beträgt **mindestens 0:30**, falls du früher anfangen musst.
- **Balken:** Set | Mindest-Puffer (30 Min) | restlicher Puffer. Der helle Strich markiert das Set-Ende,
  der orange Strich den Mindest-Puffer.
- **Was noch fehlt**, in drei Stufen:
  1. *Set noch nicht voll* (grün): „Bis zum Set-Ende noch 0:36 h ≈ 8 Titel · bis Mindest-Puffer … · bis voller Puffer …“
  2. *Set voll, Mindest-Puffer fehlt* (orange): „Set erreicht – Mindest-Puffer fehlt noch 0:18 h ≈ 4 Titel“
  3. *Mindest-Puffer erreicht* (gold): „✓ Mindest-Puffer erreicht. Bis zum vollen Puffer noch …“,
     danach (grün): „✓ Set und Puffer sind voll“
  Die geschätzte Titelzahl richtet sich nach der Durchschnittslänge deiner Titel.

In der Seitenleiste steht neben jeder Playlist Titelanzahl und Spielzeit, z. B. `18 · 1:24`.
Unten in der Statuszeile siehst du, wie lang die markierten Titel zusammen sind.

---

## 7. Anhören und Abspielen

- **Doppelklick** auf einen Titel spielt ihn ab. Danach geht es mit der angezeigten Liste weiter.
- **Leertaste** = Play/Pause
- **Shuffle-Knopf** = Zufallswiedergabe
- Auf die Fortschrittsleiste klicken = an diese Stelle springen
- Zurück-Knopf: zuerst an den Anfang des Titels, beim zweiten Klick zum vorherigen Titel

Fehlt eine Datei oder ist sie defekt, wird sie mit einem Hinweis übersprungen.

**Soundkarte wählen:** unten rechts auf das Lautsprecher-Symbol neben der Lautstärke klicken und die Soundkarte
auswählen (z. B. Kopfhörer oder USB-Audio-Interface). Ein laufender Titel spielt an derselben Stelle weiter.
Ist sie nicht angeschlossen, nimmt das Programm automatisch die Windows-Standard-Soundkarte.

---

## 8. Export als M3U8 (für deinen DJ-Player oder Rekordbox) und als CSV-Tabelle

Eigene Playlist, eigenen Ordner, **iTunes-Playlist** oder Ordner auf dem PC wählen, dann oben rechts auf
**„Exportieren …“** klicken und das Format wählen (oder Rechtsklick in der Seitenleiste).

- **Playlist:** wird als eine `.m3u8`-Datei gespeichert, in deiner Set-Reihenfolge.
- **Ordner:** Alle Playlists darin werden als einzelne `.m3u8` gespeichert. Unterordner werden
  als Unterordner angelegt, z. B. `DJ Club 1\Warm-up.m3u8`.
- Die Dateien enthalten die **vollständigen Pfade** zu deinen Musikdateien. Deshalb funktionieren sie
  auf dem PC, auf dem die Musik an genau diesem Ort liegt.
- Fehlt eine Musikdatei, sagt dir das Programm nach dem Export, wie viele es sind.
- In Rekordbox: Playlist anlegen › Rechtsklick › *Playlist importieren* › `.m3u8` wählen
  (oder die Datei einfach in die Playlist-Spalte ziehen).

**CSV-Tabelle** (zum Auswerten in Excel, LibreOffice, Google Tabellen): enthält die angezeigte Liste mit Interpret,
Titel, Jahr, Genre, Dauer, BPM, Key, Energy, den Übergängen, Kommentar, Album und Pfad. Excel öffnet sie per
Doppelklick mit richtigen Spalten und Umlauten. Auch per Rechtsklick in der Titelliste › *Liste als CSV-Tabelle speichern …*

---

## 9. Bildschirm und Bedienung

- **Hell oder dunkel:** oben rechts auf Sonne bzw. Mond klicken. Die Wahl bleibt gespeichert.
- **Hilfe:** oben rechts „Hilfe“ oder **F1**. Dort steht alles zum Nachlesen, mit Suche.

| Taste | Wirkung |
|---|---|
| **Strg + Plus / Strg + Minus** (oder Strg + Mausrad) | alles größer oder kleiner (für 14″ oder 32″) |
| **Strg + 0** | Zoom zurück auf 100 % |
| **Strg + F** | in die Suche springen |
| **F1** | Hilfe öffnen |
| **Strg + K** | Camelot-Rad groß zeigen / ausblenden |
| **Strg + Enter** | markierten Titel abspielen |

Fenstergröße, Position, Zoom, Lautstärke und Richtwerte merkt sich das Programm.

---

## 10. Wo liegen meine Daten? (Sicherung)

`%AppData%\Musikorganizer\` (in die Adresszeile des Explorers eintippen)

| Datei | Inhalt |
|---|---|
| `meine-daten.json` | deine Ordner, Playlists, Richtwerte, eigene Notizen (Kommentar) |
| `meine-daten.bak.json` | automatische Sicherung des vorherigen Stands |
| `datei-cache.json` | gemerkte Tags deiner Musikdateien (nur zur Beschleunigung, darf gelöscht werden) |
| `fehlerprotokoll.txt` | nur falls einmal ein Fehler auftritt |

Hast du das Programm schon unter dem alten Namen „Cristinas Musikbibliothek“ benutzt, übernimmt der
Musikorganizer beim ersten Start automatisch deine Playlists und Einstellungen von dort. Der alte Ordner
bleibt als Sicherung liegen.

Zum Sichern einfach diesen Ordner kopieren, z. B. auf einen USB-Stick.
Für den zweiten PC: Ordner dorthin kopieren.

---

## 11. Stabilität

- Die Wiedergabe läuft über **NAudio** und **Windows Media Foundation**, das ist die Audio-Technik von
  Windows selbst. Die Tonausgabe hat einen eigenen Hintergrund-Thread, die Oberfläche blockiert also nicht.
- Jeder Abspielvorgang ist abgesichert: Eine defekte Datei erzeugt nur einen Hinweis und keinen Absturz.
- Musikdateien werden über eine Sperre **nur zum Lesen** geöffnet. Schreiben ist technisch ausgeschlossen.
  Beschädigte oder unbekannte Dateien führen nur dazu, dass Interpret und Titel aus dem Dateinamen kommen.
- Ordner auf dem NAS werden im Hintergrund gelesen. Ein langsames oder ausgeschaltetes NAS blockiert die
  Oberfläche nicht.
- Ein zusätzliches Sicherheitsnetz fängt unerwartete Fehler ab. Das Programm meldet sie und läuft weiter.
- Gespeichert wird so, dass nichts verloren geht: Zuerst wird in eine Zwischendatei geschrieben, dann
  getauscht, und es gibt immer eine Sicherung.

---

## Nächste mögliche Schritte (aus dem Gesamtfahrplan)

- Phase 3: Filter für Key (Camelot) und kombinierte Filter
- Ein richtiges Installationsprogramm mit Startmenü-Eintrag und eigenem Symbol
- Phase 6: Export mit Rekordbox testen (M3U8 ist schon drin)
