<img src="icon.png" alt="Musikorganizer-Icon" width="96" align="right">

# 🎧 Musikorganizer

**Ein Windows-Programm, mit dem DJs ihre Musik ordnen und gute Sets planen können.**
Der Musikorganizer zeigt zu jedem Titel **BPM, Key und Energy**, zum Beispiel aus Mixed In Key, und hilft dabei,
Playlists zu bauen, die rund laufen: ohne holprige Tempo-Sprünge, mit passenden Tonarten
und dem richtigen Energie-Verlauf.

Die Musik kann auf dem PC liegen, auf einer USB-Festplatte oder auf einem NAS. Wer iTunes benutzt, kann
zusätzlich seine iTunes-Bibliothek einlesen. **iTunes ist aber nicht nötig.**

> **Das wichtigste Versprechen:** Der Musikorganizer **verändert, verschiebt oder löscht niemals Musikdateien** und
> ändert auch nichts an iTunes. Er liest nur. Alles, was du im Programm machst (Playlists, Notizen, geänderte
> BPM-Werte), speichert er in seiner eigenen Datei.

---

## Inhalt

1. [Auf einen Blick](#1-auf-einen-blick)
2. [Starten](#2-starten)
3. [Die Oberfläche](#3-die-oberfläche)
4. [Die Funktionen im Detail](#4-die-funktionen-im-detail)
5. [Tastenkürzel](#5-tastenkürzel)
6. [Wo die Daten liegen](#6-wo-die-daten-liegen)
7. [Wie das Programm aufgebaut ist (für Neugierige)](#7-wie-das-programm-aufgebaut-ist-für-neugierige)
8. [Selbst bauen und weiterentwickeln](#8-selbst-bauen-und-weiterentwickeln)

---

## 1. Auf einen Blick

| Funktion | Was sie macht |
|---|---|
| **Dieser PC** | Laufwerke, Ordner und Unterordner durchsuchen wie im Explorer, auch USB und NAS |
| **iTunes (optional)** | iTunes-Playlists und -Ordner anzeigen, nur zum Lesen |
| **BPM · Key · Energy** | werden aus den Musikdateien gelesen (Mixed In Key, bpm-tunes, Rekordbox-Tags …) |
| **Eigene Set-Playlists** | in eigenen Ordnern, mit Schloss gegen versehentliche Änderungen |
| **Lernhilfen** | Richtwerte (BPM 110–130, Energy 4–10), BPM- und Energy-Sprünge, passende Camelot-Keys |
| **Set-Planung** | zeigt, wie viel Spielzeit schon da ist und wie viele Titel bis zum 2-Stunden-Set plus Puffer fehlen |
| **Camelot-Rad** | klein in der Leiste, mit einem Klick groß |
| **Player** | zum Vorhören, der Reihe nach oder zufällig (Shuffle) |
| **Import / Export** | Playlists als `.m3u8` / `.m3u` einladen und ausgeben (auch iTunes-Playlisten), z. B. für Rekordbox oder einen DJ-Player |
| **CSV-Tabelle** | jede Liste zum Auswerten in Excel, LibreOffice oder Google Tabellen speichern |
| **Soundkarte** | die Wiedergabe-Soundkarte selbst wählen, z. B. Kopfhörer oder USB-Audio-Interface |
| **Hell oder dunkel** | dunkel (Anthrazit mit cremefarbener Schrift) oder hell, per Knopf umschaltbar; Zoom für Laptop und großen Monitor |
| **Hilfe im Programm** | Knopf „Hilfe“ oder F1: alle Funktionen zum Nachlesen, mit Suche |

---

## 2. Starten

**Am einfachsten:** die fertige Datei `Musikorganizer.exe` doppelklicken. Sie braucht keine Installation und kein
extra .NET. Beim ersten Start warnt Windows eventuell („Der Computer wurde durch Windows geschützt“), weil das
Programm nicht von einer großen Firma signiert ist. Dann auf **„Weitere Informationen“ › „Trotzdem ausführen“** klicken.

**Mit Visual Studio:** `Musikorganizer.sln` öffnen und **F5** drücken (siehe [Abschnitt 8](#8-selbst-bauen-und-weiterentwickeln)).

Läuft auf **Windows 10 und 11**.

Beim ersten Start zeigt ein **Willkommens-Bildschirm** die drei Schritte zur ersten Playlist: Musikordner wählen,
Playlist anlegen, Titel hineinlegen. Mit dem Knopf **„Musikordner wählen …“** geht es direkt los.

---

## 3. Die Oberfläche

```
┌───────────────────────────────────────────────────────────────────────────────────────┐
│ [iTunes-XML öffnen …] [Neu einlesen]  (◎ Camelot-Rad)  Richtwerte: BPM 110–130 …  🔍 │  ← Werkzeugleiste
├─────────────────────────┬─────────────────────────────────────────────────────────────┤
│ BIBLIOTHEK · nur lesen  │  Warm-up 22 Uhr   [Set-Playlist · bearbeitbar]   [Export …] │  ← Kopfzeile
│ 🖥 Dieser PC            │  ┌ Set-Planung ─────────────────────────────────────────┐   │
│    ♪ Musik              │  │ 18 Titel · 1:24 h von 2:00 h  ███████░░░ │Puffer│     │   │
│    💽 Datenträger (C:)  │  └──────────────────────────────────────────────────────┘   │
│    🌐 Netzlaufwerk (Z:) │   # Interpret  Titel  Jahr Dauer BPM ΔBPM Key Übergang …    │
│ ⭐ Netzwerk & Favoriten │   1 …                                                       │  ← Titelliste
│ ♪ iTunes                │   2 …                                                       │
│ ═══════════════════════ │                                                             │
│ MEINE SET-PLAYLISTS     │                                                             │
│ 📁 DJ Club 1            │                                                             │
│    ♫ Warm-up 22 Uhr     │                                                             │
│ [+ Ordner][+ Playlist]  │                                                             │
├─────────────────────────┴─────────────────────────────────────────────────────────────┤
│  ⏮ ▶ ⏭  🔀   Interpret – Titel   0:42 ━━━━━━○──────── 5:31        🔊 ━━━━○            │  ← Player
├───────────────────────────────────────────────────────────────────────────────────────┤
│ 18 Titel · Gesamtdauer 1:24:10                       Hinweise und Meldungen           │  ← Statuszeile
└───────────────────────────────────────────────────────────────────────────────────────┘
```

- **Links oben, „Bibliothek“:** Dort kommt die Musik her. Dieser Bereich wird **nur gelesen**.
- **Der Strich** in der Mitte trennt die Bibliothek von deinen eigenen Sachen. Man kann ihn mit der Maus verschieben.
- **Links unten, „Meine Set-Playlists“:** deine eigenen Ordner (goldenes Ordnersymbol) und Playlists (grüne Note ♫).
- **Rechts:** die Titel dessen, was links ausgewählt ist.

---

## 4. Die Funktionen im Detail

### 4.1 Dieser PC: Musik aus Ordnern, von USB und vom NAS

- **Dieser PC** zeigt den Windows-Ordner **Musik** und alle **Laufwerke**: Festplatten, USB-Sticks und -Platten
  sowie verbundene **Netzlaufwerke** (z. B. ein NAS als Laufwerk `Z:`).
- Ist eine iTunes-Bibliothek geladen, startet **Dieser PC** zugeklappt, damit es nicht stört. Ein Klick auf den Pfeil öffnet es.
- Über den kleinen Pfeil klappt man **Ordner und Unterordner** auf. Die Unterordner werden erst beim Aufklappen gelesen,
  deshalb geht das auch bei sehr großen Sammlungen schnell.
- **Ordner anklicken:** Rechts erscheinen alle Musikdateien darin. Erkannt werden **MP3, FLAC, WAV, AIFF,
  M4A/AAC, OGG, Opus und WMA**.
- **„Mit Unterordnern“** (oben rechts) zeigt auch die Musik aus allen Unterordnern, z. B. den ganzen Ordner *House*.
- **Beim ersten Mal** liest das Programm die Angaben aus jeder Datei und zeigt dabei den Fortschritt. Danach
  merkt es sie sich, und der Ordner ist beim nächsten Mal sofort da. Wurde eine Datei verändert (z. B. neu mit
  Mixed In Key analysiert), liest es sie automatisch neu.
- Hat eine Datei keine Angaben (Tags), nimmt das Programm Interpret und Titel aus dem Dateinamen:
  `01 - Interpret - Titel.mp3` → *Interpret* / *Titel*.
- Versteckte Ordner, Systemordner und Mac-Hilfsdateien (`._…`) werden ausgelassen.

**Netzwerk & Favoriten:** Ein NAS ohne Laufwerksbuchstaben fügt man per Rechtsklick › **„Netzwerkpfad eingeben …“**
hinzu, z. B. `\\NAS\Musik` oder `\\192.168.1.20\Musik`. Genauso kann man sich jeden Ordner merken
(Rechtsklick auf einen Ordner › *Zu Favoriten hinzufügen*). Ist das NAS ausgeschaltet, bleibt der Ordner einfach
leer. Das Programm hängt nicht und stürzt nicht ab.

**Rechtsklick auf einen Ordner:**
- *Musik dieses Ordners zu Playlist hinzufügen* (mit allen Unterordnern)
- *Neue Playlist mit dieser Musik …*
- *Mit Unterordnern anzeigen*, *Zu Favoriten hinzufügen / entfernen*, *Im Explorer öffnen*, *Aktualisieren*

Rechtsklick auf **Dieser PC** › *Laufwerke aktualisieren* findet z. B. eine gerade eingesteckte USB-Platte.

### 4.2 iTunes (optional)

- Oben **„iTunes-XML öffnen …“** wählt die Datei `iTunes Library.xml` aus. In iTunes muss dafür unter
  *Bearbeiten › Einstellungen › Erweitert* die XML-Freigabe eingeschaltet sein, oder man exportiert sie über
  *Datei › Mediathek › Mediathek exportieren …*.
- Danach erscheint in der Bibliothek der Punkt **iTunes** mit „Bibliothek – alle Titel“ und allen Playlists und Ordnern.
- Beim nächsten Start wird die XML automatisch wieder geladen. Nach Änderungen in iTunes: **„Neu einlesen“**.
- Liegt eine Musikdatei sowohl in iTunes als auch in einem Ordner, nimmt das Programm den iTunes-Titel, damit nichts
  doppelt vorkommt.

### 4.3 Woher BPM, Key und Energy kommen

**Mixed In Key** schreibt seine Ergebnisse in den Kommentar, z. B. `124 - 8A - 6` oder `8A - Energy 6`.
Der Musikorganizer versteht diese Schreibweisen:

| Steht im Kommentar | wird zu |
|---|---|
| `124 - 8A - 6` | BPM 124 · Key 8A · Energy 6 |
| `8A - Energy 6 - tolles Intro` | Key 8A · Energy 6 |
| `Am - 6` | Key 8A (Am wird in Camelot umgerechnet) · Energy 6 |

Außerdem liest er die üblichen Tag-Felder: **BPM** (TBPM/BPM), **Tonart** (TKEY/INITIALKEY), **EnergyLevel**, die
**Gruppierung** sowie Jahr, Titel, Interpret, Album, Genre und Dauer (z. B. von **bpm-tunes**).
Stehen in Kommentar und BPM-Feld **unterschiedliche** Werte, gilt der **Kommentar von Mixed In Key**. Das BPM-Feld
kann von einem anderen Programm oder einer älteren Analyse stammen.

In der Spalte **Kommentar** steht der **vollständige Text**, so wie Mixed In Key ihn geschrieben hat, z. B. `124 - 8A - 6`.

Hat Mixed In Key die Werte **vor den Künstlernamen oder den Titel** geschrieben (`111 - 2B - 7 - Saint Motel`), zeigt die
Spalte **Interpret** bzw. **Titel** nur `Saint Motel`. Fehlen BPM, Key oder Energy sonst in der Datei, werden sie von dort übernommen.
Steht nur `119 - 5A - 6` da, wird der Albumkünstler bzw. der Name aus dem Dateinamen gezeigt. Die Datei bleibt unverändert.

**BPM, Key und Energy sind schreibgeschützt.** Sie stehen immer genau so da, wie Mixed In Key bzw. die Datei sie
liefert, und lassen sich im Programm nicht verändern. Soll ein Wert anders sein, analysiert man den Titel
in Mixed In Key neu.

**Kommentar:** Ab Werk ist auch der Kommentar schreibgeschützt. Wer eigene Notizen eintragen möchte, schaltet das per
**Rechtsklick in der Titelliste › „Kommentar bearbeiten erlauben“** ein. Danach: Zelle anklicken, **F2** drücken oder
einfach lostippen, mit Enter übernehmen. (Ein Doppelklick spielt den Titel ab.) Die Notiz speichert das Programm nur
für sich, nie in der Datei. Das speichert das
Programm **nur in seinen eigenen Daten**, die Musikdatei bleibt unverändert.

### 4.4 Die Spalten der Titelliste

| Spalte | Bedeutung |
|---|---|
| **#** | Position (in eigenen Playlists: die Reihenfolge im Set) |
| **Interpret, Titel, Jahr, Dauer** | aus der Datei bzw. iTunes |
| **Genre** | Musikrichtung aus der Datei bzw. iTunes (z. B. von bpm-tunes oder OneTagger) |
| **BPM** | Tempo |
| **Δ BPM** | Tempo-Sprung zum vorherigen Titel, z. B. `+3` oder `−7` (nur in eigenen Playlists) |
| **Key** | Tonart im Camelot-System (1A … 12B) |
| **Key-Übergang** | ✓ passt / ✗ passt nicht zum vorherigen Titel (nur in eigenen Playlists) |
| **Energy** | Energie 1–10 von Mixed In Key |
| **Δ Energy** | Energie-Sprung zum vorherigen Titel (nur in eigenen Playlists) |
| **Kommentar, Album, Pfad** | vollständiger Kommentar (z. B. `124 - 8A - 6`), Album, Speicherort der Datei |

**Spalten ein- und ausblenden:** Rechtsklick auf eine Spaltenüberschrift. *Jahr, Kommentar, Genre, Album* und *Pfad* lassen
sich dort an- und abhaken. Damit die Liste übersichtlich bleibt, sind **Album und Pfad ab Werk ausgeblendet**.
„Standard wiederherstellen“ setzt das zurück.

**Sortieren:** Ein Klick auf die Spaltenüberschrift sortiert aufsteigend, ein zweiter absteigend. Ein Pfeil zeigt die
Richtung. Leere Werte stehen immer unten. Keys werden musikalisch sortiert (1A, 1B, 2A …), nicht alphabetisch.
Ein Klick auf **#** stellt die Set-Reihenfolge wieder her.

**Suche** (Strg + F): sucht in **Interpret, Titel, Album, Genre und Jahr**. Mehrere Wörter grenzen die Suche ein:
`Deep House 2019` findet alle Deep-House-Titel aus 2019. Ein Jahr muss vollständig eingegeben werden (`2019`, nicht `19`).

### 4.5 Lernhilfen: Richtwerte und Sprünge

**Richtwerte** (oben in der Leiste, frei einstellbar):
- **BPM-Range**, Standard **110–130**
- **Energy-Bereich**, Standard **4–10** (Energy 1–3 ist für den Club meist zu ruhig)

Titel außerhalb der Richtwerte werden **ausgegraut**. Mit „Ausgegraute ausblenden“ verschwinden sie ganz.
Das kleine **„?“** neben den Richtwerten erklärt kurz, was die Werte und die Markierungen bedeuten.
Das ist als Lernhilfe gedacht: Man sieht sofort, was ins Set passt.

**In eigenen Playlists** zeigt das Programm zu jedem Übergang:
- **Δ BPM:** Sprünge von **mehr als 5 BPM** werden rot markiert, weil der Übergang sonst holprig wird.
- **Δ Energy:** Sprünge von **mehr als 2** werden markiert.
- **Key-Übergang** nach den Camelot-Regeln. Harmonisch passt es, wenn der nächste Titel
  - **die gleiche Zahl und den gleichen Buchstaben** hat (8A → 8A),
  - **eine Zahl weiter oder zurück** liegt, bei gleichem Buchstaben (8A → 9A oder 7A, auch 12 ↔ 1),
  - **die gleiche Zahl mit dem anderen Buchstaben** hat (8A → 8B, Moll ↔ Dur).

  Fährt man mit der Maus über eine markierte Zelle, steht dort die Erklärung, bei einem ✗ auch,
  welche Keys gepasst hätten.

Über der Liste fasst die Set-Planung zusammen, wie viele große Sprünge und unpassende Übergänge es gibt.

### 4.6 Set-Planung

Bei jeder eigenen Playlist steht oben ein Balken:
- **Titel** und **Spielzeit** bisher
- **Ziel:** Set-Länge (Standard **2 Stunden**) plus **Puffer** (Standard **1 Stunde**, Minimum **30 Minuten**)
- Der Balken zeigt drei Bereiche: Set, Mindest-Puffer und Rest-Puffer
- **Wie viel noch fehlt**, auch als ungefähre Zahl von Titeln (nach der durchschnittlichen Titellänge)

Set-Länge und Puffer lassen sich für jede Playlist einzeln einstellen.

### 4.7 Eigene Ordner und Set-Playlists

- **+ Ordner / + Playlist** (unten links) oder Rechtsklick › *Neuer Ordner / Neue Playlist*.
  Ist ein Ordner ausgewählt, entsteht das Neue darin.
- **Titel hinzufügen**, auf vier Wegen:
  1. Titel markieren › **Rechtsklick › Zu Playlist hinzufügen** (oder *Neue Playlist mit diesen Titeln*)
  2. Rechtsklick auf einen Ordner in „Dieser PC“ › *Musik dieses Ordners zu Playlist hinzufügen*
  3. **Aus dem Windows-Explorer ziehen:** Dateien oder ganze Ordner auf die Playlist fallen lassen
  4. Knopf **„Dateien hinzufügen …“** oben in der geöffneten Playlist

  Doppelte Titel werden erkannt und nicht zweimal aufgenommen.
- **Reihenfolge:** Alt + ↑ / Alt + ↓ oder Rechtsklick › *Nach oben / Nach unten*
- **Entfernen:** Entf. Das entfernt den Titel nur aus der Playlist, die Datei bleibt.
- **Umbenennen** (F2), **Verschieben nach …**, **Duplizieren**, **Löschen** (mit Rückfrage)
- **🔒 Abschließen / Freigeben:** Eine abgeschlossene Playlist oder ein abgeschlossener Ordner kann nicht mehr
  verändert, umbenannt oder gelöscht werden. Ein abgeschlossener Ordner schützt alles, was darin liegt.
- **Ordner anklicken** zeigt alle Titel aus allen Playlists darin.

### 4.8 Playlists einladen (Import)

Knopf **„Import“** (oder Rechtsklick › *Playlists einladen*): `.m3u8`- und `.m3u`-Dateien, z. B. aus Rekordbox oder
von früheren Exporten. Mehrere auf einmal sind möglich. Die Titel werden mit iTunes abgeglichen, sonst liest das
Programm BPM, Key und Energy direkt aus den Dateien. Nicht auffindbare Dateien erscheinen **rot und kursiv**.

### 4.9 Export als M3U8 und als CSV-Tabelle

Oben rechts der Knopf **„Exportieren …“**. Er steht bei eigenen Playlists und Ordnern, bei **iTunes-Playlisten**
und bei Ordnern auf dem PC. Er bietet zwei Formate an:

**M3U8-Playlist** für den DJ-Player oder Rekordbox. Bei einem eigenen Ordner wird jede Playlist darin eine eigene Datei,
die Unterordner bleiben erhalten. iTunes-Playlisten lassen sich auch per Rechtsklick in der Seitenleiste exportieren.
Das Format `.m3u8` lesen **Rekordbox, Serato, Traktor, VirtualDJ, Mixxx, VLC** und die meisten DJ-Player.
Die Datei enthält die vollständigen Pfade zu den Musikdateien. Geschrieben werden nur Playlist-Dateien,
nie Musikdateien.

**CSV-Tabelle** zum Auswerten, z. B. in Excel, LibreOffice oder Google Tabellen. Sie enthält genau die angezeigte Liste
(mit Sortierung und Suche): Nr, Interpret, Titel, Jahr, Genre, Dauer, BPM, Key, Energy, die Übergänge
(Δ BPM, Key-Übergang, Δ Energy), Kommentar, Album und Pfad. Sie wird mit Semikolon und UTF-8 gespeichert, damit Excel
sie per Doppelklick mit richtigen Spalten und Umlauten öffnet. Auch per Rechtsklick in der Titelliste ›
*Liste als CSV-Tabelle speichern …*

### 4.10 Player zum Vorhören

- **Doppelklick** auf einen Titel (oder Strg + Enter) spielt ab. Danach geht es mit dem nächsten Titel der Liste
  weiter, in der gerade angezeigten Sortierung.
- **Leertaste:** Pause / weiter
- **⏮** springt zuerst an den Anfang des Titels, ein zweiter Klick zum vorherigen Titel. **⏭** spielt den nächsten.
- **🔀 Shuffle** spielt zufällig. Rechtsklick auf eine Playlist › *Zufällig abspielen*.
- Fortschrittsbalken zum Spulen, Lautstärkeregler. Der laufende Titel ist in der Liste hervorgehoben.
- Fehlt eine Datei oder ist sie defekt, wird sie übersprungen. Es gibt einen Hinweis, aber keinen Absturz.
- **Soundkarte wählen:** auf das Lautsprecher-Symbol neben der Lautstärke klicken und z. B. Kopfhörer oder ein
  USB-Audio-Interface auswählen. Ein laufender Titel spielt an derselben Stelle auf der neuen Soundkarte weiter.
  Ist die gewählte Soundkarte nicht angeschlossen, nimmt das Programm automatisch die Windows-Standard-Soundkarte.

### 4.11 Camelot-Rad

Das kleine runde Bild oben in der Leiste ist das **Camelot-Rad**. Ein Klick (oder Strg + K) zeigt es groß im selben
Fenster, darunter die eigene BPM-Range und den Hinweis, dass BPM-Sprünge nicht zu groß sein sollen.

### 4.12 Bildschirmgröße (Laptop und großer Monitor)

Das Programm passt sich der Bildschirmauflösung an (z. B. 14-Zoll-Laptop oder 32-Zoll-Monitor). Zusätzlich lässt sich
alles **vergrößern und verkleinern**: Strg + Plus / Minus, Strg + Mausrad, Strg + 0 setzt zurück.
Fenstergröße, Position und Zoom werden beim Beenden gemerkt.

**Hell oder dunkel:** Der Knopf mit der Sonne bzw. dem Mond oben rechts schaltet sofort zwischen dunklem Design
(Anthrazit mit cremefarbener Schrift) und hellem Design (warmes Cremeweiß mit dunkler Schrift) um. Die Wahl bleibt gespeichert.

### 4.13 Hilfe im Programm

Oben rechts der Knopf **„Hilfe“** oder die Taste **F1** öffnet ein Hilfe-Fenster. Links stehen die Themen, rechts der Text.
Oben links lässt sich die Hilfe durchsuchen. Das Fenster kann offen bleiben, während man weiterarbeitet.

---

## 5. Tastenkürzel

| Taste | Wirkung |
|---|---|
| **Doppelklick** / **Strg + Enter** | Titel abspielen |
| **Leertaste** | Pause / weiter |
| **Strg + F** | Suche |
| **Strg + K** | Camelot-Rad groß zeigen |
| **Strg + Plus / Minus / 0**, **Strg + Mausrad** | Zoom größer / kleiner / zurück |
| **Alt + ↑ / ↓** | Titel in der Playlist nach oben / unten |
| **Entf** | Titel aus der Playlist entfernen bzw. Playlist/Ordner löschen (Seitenleiste) |
| **F2** | Playlist oder Ordner umbenennen |
| **F1** | Hilfe öffnen |

---

## 6. Wo die Daten liegen

Alles, was das Programm speichert, liegt pro Windows-Benutzer in
`%AppData%\Musikorganizer\` (diese Zeile in die Adresszeile des Explorers eintippen):

| Datei | Inhalt |
|---|---|
| `meine-daten.json` | eigene Ordner und Playlists, Richtwerte, eigene Notizen (Kommentar), Favoriten, Fenster und Zoom |
| `meine-daten.bak.json` | automatische Sicherung des vorherigen Stands |
| `datei-cache.json` | gemerkte Angaben aus den Musikdateien (nur zur Beschleunigung, darf gelöscht werden) |
| `fehlerprotokoll.txt` | nur vorhanden, wenn einmal ein Fehler aufgetreten ist |

**Sichern oder auf einen zweiten PC mitnehmen:** einfach diesen Ordner kopieren.
Weil jeder Windows-Benutzer seinen eigenen Ordner hat, kann man das Programm weitergeben, ohne dass sich
Playlists vermischen.

---

## 7. Wie das Programm aufgebaut ist (für Neugierige)

### 7.1 Die Technik

| Baustein | Wofür |
|---|---|
| **C# und .NET 8** | die Programmiersprache und die Grundlage von Microsoft |
| **WPF** (Windows Presentation Foundation) | die Fenster-Oberfläche von Windows |
| **NAudio** | Abspielen der Musik über die Audio-Technik von Windows |
| **TagLib#** | Lesen der Angaben (Tags) aus MP3, FLAC, M4A … – nur lesend |

### 7.2 Das Prinzip

Das Programm ist in drei Schichten aufgeteilt, wie ein Restaurant:

```mermaid
flowchart LR
    subgraph Quellen["Woher die Musik kommt (nur lesen)"]
        A["Ordner auf PC / USB / NAS"]
        B["iTunes-XML"]
        C["M3U8-Playlists"]
    end
    subgraph Services["Küche: Services"]
        D["AudioFiles + FileTagCache<br/>Tags lesen und merken"]
        E["ITunesLibraryReader<br/>iTunes-XML lesen"]
        F["M3uImporter / M3uExporter"]
        G["MetadataParser<br/>Mixed-In-Key-Text verstehen"]
        H["CamelotRules<br/>passt der Key?"]
        I["AudioPlayer + PlaybackQueue"]
        J["UserDataStore<br/>sicher speichern"]
    end
    subgraph UI["Gastraum: Oberfläche"]
        K["MainWindow<br/>Seitenleiste, Titelliste, Player"]
    end
    A --> D --> G
    B --> E --> G
    C --> F
    D & E & F & H & I --> K
    K <--> J
    J --> L[("%AppData%\\Musikorganizer")]
```

- **Models (die Zutaten):** beschreiben, *was* es gibt: einen Titel, eine Playlist, einen Ordner.
- **Services (die Küche):** erledigen die Arbeit: Dateien lesen, Mixed-In-Key-Text auswerten, Keys prüfen,
  abspielen, speichern. Sie wissen nichts von Fenstern und lassen sich deshalb automatisch testen.
- **Oberfläche (der Gastraum):** zeigt alles an und reagiert auf Klicks.

### 7.3 Die Dateien

```
Musikorganizer.sln            Projektmappe für Visual Studio
LIESMICH.md                   ausführliche Bedienungsanleitung
README.md                     diese Übersicht
Musikorganizer/
├─ Musikorganizer.csproj      Projektdatei (Name, Version, Pakete NAudio und TagLib#)
├─ app.manifest               scharfe Darstellung auf jedem Bildschirm (DPI), lange Pfade
├─ App.xaml / App.xaml.cs     Programmstart, Sicherheitsnetz gegen Abstürze, Fehlerprotokoll
├─ Theme.xaml                 Aussehen von Knöpfen, Listen, Menüs, Scrollbalken
├─ Themes/Dark.xaml           Farben dunkel (Anthrazit + Creme)
├─ Themes/Light.xaml          Farben hell (Cremeweiß + dunkle Schrift)
├─ MainWindow.Simple.cs       Spalten ein/aus, Willkommen, Hell/Dunkel, Soundkarte, Hilfe, CSV
├─ Assets/Hilfe.txt           die Texte der Hilfe (F1)
├─ MainWindow.xaml            Aufbau des Hauptfensters (Leiste, Seitenleiste, Liste, Player)
├─ MainWindow.xaml.cs         was beim Klicken passiert: Playlists, Sortieren, Sprünge, Set-Planung,
│                             Export/Import, Player, Zoom, Tastenkürzel
├─ MainWindow.Files.cs        „Dieser PC“: Laufwerke, Ordner, NAS-Favoriten, Dateien in Playlists holen,
│                             Ziehen aus dem Explorer
├─ GlobalUsings.cs            technische Kleinigkeit (gemeinsame Verweise)
├─ Assets/camelot-wheel.jpg   das Bild des Camelot-Rads
├─ Models/                    ── die Zutaten ──
│  ├─ Track.cs                ein Titel: Interpret, Titel, Jahr, Dauer, Pfad, BPM, Key, Energy, Kommentar
│  ├─ TrackRow.cs             eine Zeile der Liste: Position + Titel + Sprünge zum Vorgänger
│  ├─ OwnItem.cs              eigener Ordner oder eigene Playlist (mit Schloss, Set-Länge, Puffer)
│  ├─ ITunesPlaylist.cs       Playlist oder Ordner aus iTunes
│  ├─ FolderNode.cs           Eintrag in „Dieser PC“ (Laufwerk, Ordner, Favorit)
│  ├─ FileTrackInfo.cs        aus einer Musikdatei gelesene Angaben (für den Zwischenspeicher)
│  ├─ UserData.cs             alles, was gespeichert wird (Playlists, Richtwerte, Favoriten …)
│  └─ Observable.cs           sorgt dafür, dass die Anzeige sich bei Änderungen selbst aktualisiert
├─ Services/                  ── die Küche ──
│  ├─ AudioFiles.cs           Musikdateien in Ordnern finden, Tags lesen (garantiert nur lesend)
│  ├─ FileTagCache.cs         merkt sich gelesene Tags → große Ordner öffnen sich beim 2. Mal sofort
│  ├─ MetadataParser.cs       versteht „124 - 8A - 6“, rechnet Am → 8A um, sortiert Keys
│  ├─ CamelotRules.cs         prüft Key-Übergänge und schlägt passende Keys vor
│  ├─ ITunesLibraryReader.cs  liest die iTunes-XML (Titel, Playlists, Ordner)
│  ├─ PlistReader.cs          liest das Apple-XML-Format, auf dem die iTunes-XML beruht
│  ├─ M3uImporter.cs          liest .m3u8/.m3u-Playlists
│  ├─ M3uExporter.cs          schreibt .m3u8-Playlists
│  ├─ CsvExporter.cs          schreibt CSV-Tabellen (Excel-freundlich)
│  ├─ RowComparer.cs          Sortierregeln der Spalten (leere Werte nach unten, Keys musikalisch)
│  ├─ AudioPlayer.cs          spielt eine Datei ab (NAudio) auf der gewählten Soundkarte, meldet Ende und Fehler
│  ├─ PlaybackQueue.cs        Reihenfolge beim Abspielen, auch zufällig
│  └─ UserDataStore.cs        speichert sicher: Zwischendatei → austauschen, mit Sicherungskopie
└─ Views/
   ├─ Prompt.cs               kleines Eingabefenster (z. B. „Name der Playlist“)
   ├─ HelpWindow.cs           das Hilfe-Fenster mit Themen und Suche
   └─ DarkTitleBar.cs         Windows-Titelleiste passend zu hell/dunkel
```

### 7.4 Was im Hintergrund passiert

**Einen Ordner öffnen:**
1. `AudioFiles` sucht die Musikdateien im Ordner (auf Wunsch mit Unterordnern). Das läuft im Hintergrund, damit
   das Fenster nicht hängt.
2. Für jede Datei fragt `FileTagCache`, ob sie schon bekannt und unverändert ist (gleiche Größe, gleiches
   Änderungsdatum). Wenn ja, nimmt er die gemerkten Angaben, sonst liest `AudioFiles` die Tags neu.
3. `MetadataParser` holt aus Kommentar und Tags BPM, Key und Energy.
4. Für jede Datei entsteht ein `Track`, und die Titelliste zeigt ihn an. Liegt die Datei auch in iTunes, wird
   der iTunes-Titel genommen.

**Eine Playlist speichern:** Eine Playlist merkt sich zu jedem Titel nur einen **Verweis** (iTunes-ID oder
Dateipfad) plus Interpret, Titel und Dauer. Die Musik selbst wird nie kopiert. Bei jeder Änderung schreibt
`UserDataStore` zuerst eine Zwischendatei und tauscht sie dann aus. So bleibt auch bei einem Stromausfall
immer ein vollständiger Stand erhalten, und `meine-daten.bak.json` hält den vorherigen fest.

**Sprünge berechnen:** Nach jeder Änderung an einer Playlist geht das Programm die Titel der Reihe nach durch und
vergleicht jeden mit seinem Vorgänger: die BPM-Differenz, die Energy-Differenz und mit `CamelotRules` den Key.

### 7.5 Sicherheit und Stabilität

- **Nur lesen:** Musikdateien werden mit einer Sperre geöffnet, die Schreiben technisch unmöglich macht. Ein
  automatischer Test prüft per Prüfsumme, dass die Dateien nach dem Lesen unverändert sind.
- **Kein Absturz bei kaputten Dateien:** Eine defekte oder unbekannte Datei wird übersprungen bzw. nur mit dem
  Dateinamen angezeigt.
- **Sicherheitsnetz:** Unerwartete Fehler werden abgefangen, gemeldet und ins `fehlerprotokoll.txt` geschrieben.
  Das Programm läuft weiter.
- **Langsames NAS:** Ordner werden im Hintergrund gelesen. Wählt man währenddessen etwas anderes aus, bricht das
  Lesen ab.

---

## 8. Selbst bauen und weiterentwickeln

1. **Visual Studio 2022** (ab 17.8) mit der Arbeitslast **„.NET-Desktopentwicklung“** installieren.
2. `Musikorganizer.sln` öffnen und **F5** drücken. Die Pakete NAudio und TagLib# lädt Visual Studio beim
   ersten Mal automatisch herunter.

**Eine einzelne `.exe` zum Weitergeben erzeugen** (Eingabeaufforderung im Projektordner):

```
dotnet publish Musikorganizer/Musikorganizer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

Danach liegt `Musikorganizer.exe` im Ordner `publish`.

---

*Version 0.1 · Ein Projekt von CrissyCodeGE*
