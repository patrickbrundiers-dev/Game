# Roadmap

Nach jedem Meilenstein folgt ein Bericht, danach wird auf die Freigabe des Auftraggebers gewartet.
Details: [Implementierungsplan](docs/implementation-plan.md).

| Meilenstein | Ziel | Status |
| --- | --- | --- |
| M0 | Technisches Fundament | Freigegeben, [Bericht](docs/reports/M0.md) |
| M1 | Weltkarte 1936, Europa im Detail: anzeigen, zoomen, Länder und Provinzen auswählen | Freigegeben, [Bericht](docs/reports/M1.md) |
| M2 | Echtzeit mit Pause, Divisionen bewegen, speichern und laden | Freigegeben, [Bericht](docs/reports/M2.md) |
| M3 | Erster Prototyp: einfacher Krieg, Armeegruppen, einfache KI, erste Produktion und Versorgung | Freigegeben, [Bericht](docs/reports/M3.md) |
| M4 | Bündnisse, Garantien, Verträge, Frieden und Kriegsziele | Freigegeben, [Bericht](docs/reports/M4.md) |
| M5 | Wirtschaft: Rohstoffe, Güter, Haushalt, Handel und Fabrikbau | Freigegeben, [Bericht](docs/reports/M5.md) |
| M6 | Seegebiete, Flotten, Truppentransport, Landungen und Seeblockade | Freigegeben, [Bericht](docs/reports/M6.md) |
| M7 | Neue Optik: Geländekarte, Truppenmarken, Oberfläche | Freigegeben, [Bericht](docs/reports/M7.md) |
| M8 | Start am 1. Februar 1933 statt 1936, kein festes Enddatum | Freigegeben, [Bericht](docs/reports/M8.md) |
| M9 | Forschungsbaum für jedes Land, bis ins Jahr 2200 mit Zukunftswaffen wie Lasern | Freigegeben, [Bericht](docs/reports/M9.md) |
| M10 | KI mit eigenen Zielen nach dem Zweiten Weltkrieg: Rivalen, Bündnisse, Kriegsgründe, Unruhe in besetzten Ländern | Freigegeben, [Bericht](docs/reports/M10.md) |
| M11 | Luftwaffe: Jäger, Schlachtflugzeuge, Bomber, Flugplätze und Flugzeuge im Forschungsbaum | Freigegeben, [Bericht](docs/reports/M11.md) |
| M12 | Einwohner und Geld: Wachstum je Provinz bis 2200, Ausgaben für Soziales und Wissenschaft | Freigegeben, [Bericht](docs/reports/M12.md) |
| M13 | Gelände, Wetter und Festungen wirken auf Kampf und Marsch, dabei den Westfeldzug neu abstimmen | Freigegeben, [Bericht](docs/reports/M13.md) |
| M14 | Friedenskonferenz und Tabelle zum Ländervergleich | Freigegeben, [Bericht](docs/reports/M14.md) |
| M15 | Ereignisse mit Auswahl und Weltzeitung | Freigegeben, [Bericht](docs/reports/M15.md) |
| M16 | Schulden, Zinsen und Wirtschaftskrisen | Freigegeben, [Bericht](docs/reports/M16.md) |
| M17 | Innenpolitik: Zufriedenheit, Parteien, Wahlen, Umstürze | Freigegeben, [Bericht](docs/reports/M17.md) |
| M18 | Kolonien werden unabhängig, abhängige Staaten | Freigegeben, [Bericht](docs/reports/M18.md) |
| M19 | Deutsche Kriegstaktiken und weitere deutsche Technologien im Forschungsbaum | Freigegeben, [Bericht](docs/reports/M19.md) |
| M20 | Stellvertreterkriege: Geld, Waffen und Freiwillige für fremde Kriege und Aufstände | Freigegeben, [Bericht](docs/reports/M20.md) |
| M21 | Atomwaffen, Abschreckung und Folgen eines Einsatzes | Freigegeben, [Bericht](docs/reports/M21.md) |
| M22 | Absprachen mit Verbündeten: Waffen, gemeinsame Landungen, Bauwünsche | Freigegeben, [Bericht](docs/reports/M22.md) |
| M23 | USA in 48 Provinzen, alte Spielstände laufen weiter | Wartet auf Freigabe, [Bericht](docs/reports/M23.md) |

M19 geht auf den Wunsch vom 28.12.2026 zurück. M13 bis M18 und M20 bis M22 gehen auf den Auftrag vom 27.12.2026 zurück, Spielideen aus der Recherche zu bekannten Mods einzubauen. Übernommen werden nur
Ideen, umgesetzt mit eigenem Code, eigenen Texten und eigenen Bildern. Jeder Meilenstein wird einzeln freigegeben.
M23 hat der Auftraggeber am 01.01.2027 gewählt.

## Ziel des ersten Prototyps (Ende M3)

- Realistische Karte Europas (M1)
- Deutschland, Frankreich, Polen, Großbritannien und Sowjetunion
- Historischer Start 1936, seit M8 Februar 1933
- Echtzeit mit Pause (M2)
- Divisionen bewegen (M2)
- Einfacher Krieg mit Kämpfen, Eroberung und Kapitulation (M3)
- Erste Armeegruppen erstellen (M3)
- Einfache KI für Länder (M3)
- Erste Produktions- und Versorgungsberechnung (M3)
- Spielstand speichern und laden (M2)

## Abnahmekriterien M0

- [x] Alle Projekte lassen sich bauen
- [x] Abhängigkeiten sind dokumentiert
- [x] Testprojekte funktionieren
- [x] Godot-Projekt startet
- [x] Simulationsengine ist unabhängig von Godot
- [x] SQLite lässt sich initialisieren
- [x] CI-Build ist eingerichtet
- [x] Dokumentation ist vollständig

## Abnahmekriterien M1

- [x] Weltkarte wird angezeigt
- [x] Ländergrenzen von 1936 und stabile Länder-IDs
- [x] Europa besitzt detaillierte Provinzen
- [x] Länder und Provinzen sind auswählbar
- [x] Zoomen und Verschieben funktionieren
- [x] Länderinformationen stammen aus dem Weltmodell
- [x] Kartenimport ist reproduzierbar, Geometrie wird geprüft
- [x] Messwerte sind dokumentiert, der Aufwand steigt bei hohem Zoom nicht
- [ ] Bildrate auf einem echten Windows-PC mit Grafikkarte geprüft

## Abnahmekriterien M2

- [x] Spieltakt ist unabhängig von der Bildrate
- [x] Pause und Geschwindigkeitsstufen
- [x] Divisionen marschieren auf dem kürzesten Weg, Befehle sind änderbar und abbrechbar
- [x] Gleicher Start und gleiche Befehle ergeben denselben Verlauf, auch nach Speichern und Laden
- [x] Beschädigte Spielstände werden gemeldet, ältere bleiben bei Fehlern erhalten
- [x] Exportierte Windows-Version speichert und lädt in der CI

## Abnahmekriterien M3

- [x] Krieg erklären, kämpfen, Provinzen erobern, Länder zur Kapitulation bringen
- [x] Armeegruppen halten eine Front oder greifen ein Land an
- [x] Fabriken bilden neue Divisionen und füllen Verluste auf
- [x] Versorgung hängt von der Entfernung über eigenes Gebiet ab
- [x] Alle übrigen Länder werden von der KI geführt, mit denselben Befehlen wie der Spieler
- [x] Gleiche Befehle ergeben denselben Verlauf, auch mitten im Krieg nach Speichern und Laden
- [x] Spielstände aus M2 lassen sich weiter laden
- [x] Exportierte Windows-Version erklärt in der CI Krieg, speichert und lädt
- [ ] Auf einem echten Windows-PC gespielt

## Abnahmekriterien M4

- [x] Verbündete und Garanten treten in den Krieg ein, wenn ein Land angegriffen wird
- [x] Truppen und Nachschub nutzen das Gebiet von Verbündeten
- [x] Spieler und KI schließen und kündigen Verträge und machen Frieden, mit denselben Befehlen
- [x] Verträge und Kriegsziele stehen im Szenario
- [x] Angriff auf Polen im September 1939 führt zum Kriegseintritt Frankreichs und Großbritanniens
- [x] Spielstände aus M2 und M3 lassen sich weiter laden

## Abnahmekriterien M5

- [x] Güter, Rohstoffe, Einwohner und Kosten stehen im Szenario
- [x] Divisionen und Fabriken brauchen Arbeit und Material, Mangel bremst die Produktion
- [x] Haushalt, Handel und Seeblockade
- [x] Spieler und KI bauen Fabriken, handeln und stellen die Wirtschaft um, mit denselben Befehlen
- [x] Aufrüstung und Eroberungen laufen langsamer als in M4
- [x] Spielstände aus M2 bis M4 lassen sich weiter laden

## Abnahmekriterien M6

- [x] Seegebiete, Häfen, Meerengen und Geschwader stehen im Szenario
- [x] Truppen erreichen Inseln und andere Erdteile über See und landen an feindlichen Küsten
- [x] Flotten kämpfen, sperren Seegebiete und schützen Transporte
- [x] Handel und Nachschub nutzen die Seewege, die stärkere Flotte unterbricht sie
- [x] Spieler und KI führen Flotten und Landungen mit denselben Befehlen
- [x] Spielstände aus älteren Meilensteinen lassen sich weiter laden

## Danach

Erste Veröffentlichung ist der Zeitraum 1933 bis 1945, die Zeit danach folgt später. Ein festes Ende gibt es nicht. Nach dem Prototyp werden die Systeme
in dieser Reihenfolge ausgebaut: Wirtschaft, Militär und Logistik, KI, Politik, Forschung und Ereignissen. Die Bündnisse aus M4 wurden vorgezogen.
Darauf folgt eine kleine, vollständige Kampagne, die externe Tester spielen. Erst wenn sie überzeugt, kommen weitere Inhalte
dazu. Der Prototyp nimmt von jedem System eine einfache Fassung vorweg.

## Abnahmekriterien M7

- [x] Gelände, Truppenmarken und Oberfläche entsprechen den freigegebenen Entwürfen
- [x] Alle bisherigen Funktionen sind weiter erreichbar
- [x] Lesbar in Fenstern von 1280 × 720 bis 1920 × 1080
- [x] Herkunft und Lizenz aller Bilder und Schriften sind eingetragen, vorgeschriebene Nennungen stehen im Spiel
- [x] Exportierte Windows-Version startet in der CI
- [ ] Bildrate auf einem echten Windows-PC mit Grafikkarte geprüft

## Abnahmekriterien M8

- [x] Das Spiel beginnt am 1. Februar 1933 mit Regierungen, Truppen, Fabriken und Verträgen dieser Zeit
- [x] Das Saargebiet steht unter Verwaltung des Völkerbunds und kommt am 1. März 1935 zu Deutschland, ohne Sonderregel im Programm
- [x] Bis Herbst 1939 verläuft die Welt ohne Eingriff des Spielers nah an der Geschichte, geprüft in drei Durchläufen
- [x] Das Spiel hat kein festes Enddatum mehr
- [x] Spielstände mit Start 1936 werden mit einer verständlichen Meldung abgelehnt
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M9

- [x] Jedes Land erforscht seinen Technologiebaum selbst, vom Computer geführte Länder ebenso
- [x] Der Baum reicht ohne große Lücken bis ins Jahr 2200, mit Lasern, Kampfläufern, Fusion und Energieschilden
- [x] Länder haben eigene Entwicklungen nach geschichtlichem Vorbild, mit Quellenliste
- [x] Technologien wirken auf Truppen, Industrie, Förderung und Bau und schalten neue Truppentypen frei
- [x] Ältere Spielstände mit Start 1933 laufen weiter
- [x] Bis Herbst 1939 bleibt der Verlauf ohne Eingriff nah an der Geschichte, geprüft in drei Durchläufen
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M10

- [x] Länder haben ab 1946 Rivalen, Bündnisse und Kriegsgründe, die aus der Lage folgen
- [x] In drei Durchläufen bis zum Jahr 2200 gibt es auch nach 1960 Kriege, Friedensschlüsse und wechselnde Bündnisse
- [x] Der Spieler sieht, was andere Länder von ihm halten und warum
- [x] Besetzte Länder können wieder unabhängig werden, der Spieler kann es mit Truppen verhindern
- [x] Verlauf bis 1941 ohne Eingriff wie in M9, geprüft in drei Durchläufen
- [x] Ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M11

- [x] Geschwader starten von Flugplätzen, haben eine Reichweite und eine Aufgabe, die der Spieler wählt
- [x] Flugzeuge kämpfen gegeneinander und schaden Truppen, Schiffen und Fabriken, Fabriken werden danach repariert
- [x] Der Forschungsbaum enthält Flugzeuge bis ins 22. Jahrhundert und Flugzeuge einzelner Länder mit Quellen
- [x] Der Computer baut Flugzeuge, verlegt sie an die Front und setzt sie ein
- [ ] Verlauf bis Juni 1940 ohne Eingriff nah an der Geschichte, geprüft in drei Durchläufen (teilweise: Alle Kriege beginnen am
  richtigen Tag, aber der Westfeldzug dauert zu lange, in einem Durchlauf fällt Frankreich nicht)
- [x] Ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M12

- [x] Einwohner jeder Provinz ändern sich von 1933 bis 2200, ab 1950 nach Zahlen der Vereinten Nationen, mit Quelle im Spiel
- [x] Krieg, Besatzung und Soziales wirken auf das Wachstum
- [x] Spieler und Computer geben Geld für Soziales und Wissenschaft aus, mit denselben Befehlen
- [x] Geld sammelt sich bei Ländern des Computers nicht mehr ohne Grenze an, geprüft in drei Durchläufen bis 2200
- [x] Verlauf bis Sommer 1940 ohne Eingriff mindestens so nah an der Geschichte wie in M11, geprüft in drei Durchläufen
- [x] Ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M13

- [x] Gelände, Flüsse, Schlamm und Schnee wirken auf Angriff, Marsch und Erholung, für alle 868 Provinzen aus Daten bestimmt
- [x] Spieler und Computer bauen Festungen mit demselben Befehl
- [x] Die Infotafel zeigt Gelände, Boden, Flüsse, Festung und den Schutz vor Angriffen
- [x] Frankreich gibt 1940 in allen sechs Durchläufen gegenüber Deutschland auf
- [x] Ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M14

- [x] Der Sieger verteilt Provinzen auf der Karte, auch an Verbündete und befreite Länder
- [x] Zahlungen und Abrüstung wirken und enden nach zehn Jahren oder mit einem neuen Krieg
- [x] Der Computer entscheidet mit demselben Befehl
- [x] Eine sortierbare Tabelle vergleicht alle Länder
- [x] Offene Konferenzen und Pflichten werden gespeichert, ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M15

- [x] Ereignisse stellen den Spieler vor eine Wahl und zeigen vorher alle Folgen
- [x] Der Computer entscheidet mit demselben Befehl, ohne Regeln für einzelne Länder im Code
- [x] Jeden Monat erscheint eine Zeitung, alte Ausgaben lassen sich nachlesen
- [x] Offene Ereignisse, Verbesserungen auf Zeit und Nachrichten werden gespeichert, ältere Spielstände laufen weiter
- [x] Gleicher Zufallswert und gleiche Befehle ergeben den gleichen Verlauf
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M16

- [x] Länder leihen Geld, zahlen Zinsen und können tilgen
- [x] Hohe Schulden werden teuer und enden im Frieden in der Staatspleite
- [x] Krisen senken die Leistung der Fabriken und greifen auf Handelspartner über
- [x] Der Spieler wählt, was gegen die Krise geschieht, der Computer nutzt dieselben Befehle
- [x] 1933 beginnt mitten in der Weltwirtschaftskrise
- [x] Schulden und Krisen werden gespeichert, ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M17

- [x] Jedes Land hat eine Regierung, Parteien mit Anhängern und eine Zufriedenheit, deren Gründe der Spieler sieht
- [x] Demokratien wählen, und Regierungen können dabei wechseln
- [x] Unzufriedene Länder können gestürzt werden, der Spieler kann etwas dagegen tun
- [x] Zufriedenheit und Regierung wirken auf Wirtschaft, Beziehungen und das Verhalten des Computers
- [x] Der Computer nutzt dieselben Befehle, ohne Regeln für einzelne Länder im Code
- [x] Die Lage von 1933 steht für alle 78 Länder im Szenario
- [x] Alles wird gespeichert, ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M18

- [x] Kolonien können eigene Länder mit Regierung, Parteien und Flagge werden, zu einer Zeit, die zur Geschichte passt
- [x] Der Spieler sieht, wie stark der Ruf nach Unabhängigkeit ist, und kann Kolonien freigeben oder den Ruf mit Truppen bremsen
- [x] Abhängige Staaten zahlen Abgaben, folgen in Kriege und werden mit der Zeit selbstständig
- [x] Ein Verlierer kann auf der Friedenskonferenz zum abhängigen Staat werden
- [x] Der Computer nutzt dieselben Befehle, ohne Regeln für einzelne Länder im Code
- [x] Alles wird gespeichert, ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M19

- [x] Der Forschungsbaum hat einen Zweig für Taktiken, mit eigenen Taktiken für Deutschland und weiteren für alle Länder
- [x] Taktiken wirken nur in ihrer Lage, und der Spieler sieht, wann das ist und was sie in einer Schlacht bringen
- [x] Weitere deutsche Technologien von 1937 bis heute, sachlich beschrieben, mit Quellen
- [x] Der Computer rechnet mit seinen Taktiken, ohne Regeln für einzelne Länder im Code
- [x] Deutschland und die Sowjetunion bleiben in den Testläufen etwa gleich stark
- [x] Ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M20

- [x] Länder helfen einer Seite in fremden Kriegen mit Geld, Waffen und Freiwilligen, ohne selbst Krieg zu führen
- [x] Hilfe für Aufstände in Kolonien und besetzten Ländern lässt deren Ruf nach Freiheit schneller wachsen
- [x] Hilfe kostet den Helfer etwas und erhöht die Spannung mit der Gegenseite, bis hin zum Krieg
- [x] Freiwillige kehren zurück, wenn der Krieg oder die Hilfe endet
- [x] Der Spieler sieht Kosten, Spannung und Wirkung seiner Hilfe
- [x] Der Computer nutzt dieselben Befehle, ohne Regeln für einzelne Länder im Code
- [x] Alles wird gespeichert, ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M21

- [x] Atomwaffen brauchen Forschung, Werke, Arbeit und Unterhalt
- [x] Ein Einsatz braucht Krieg und Träger in Reichweite, und der Spieler muss ihn bestätigen
- [x] Tote, zerstörte Fabriken, Verstrahlung und Schock treffen das Ziel, Ruß trifft bei vielen Einsätzen die ganze Welt
- [x] Angegriffene schlagen zurück, und der Spieler sieht vorher, womit er rechnen muss
- [x] Der Computer rüstet nur bei Bedarf und greift niemanden an, dessen Gegenschlag er fürchten muss
- [x] Keine Regeln für einzelne Länder im Code
- [x] Alles wird gespeichert, ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M22

- [x] Nur Verbündete lassen sich um Waffen, Festungen, Fabriken, Truppen und gemeinsame Landungen bitten
- [x] Der Computer antwortet mit einem Grund, bittet selbst und hält seine Zusagen, solange er kann
- [x] Eine gemeinsame Landung hat Ort und Tag, und beide sehen, wer unterwegs ist
- [x] Gehaltene und gebrochene Zusagen wirken auf die Beziehungen
- [x] Eine viel mildere Regierung als üblich greift keine Nachbarn mehr an
- [x] Keine Regeln für einzelne Länder im Code
- [x] Alles wird gespeichert, ältere Spielstände laufen weiter
- [x] Exportierte Windows-Version startet in der CI

## Abnahmekriterien M23

- [x] Die USA bestehen aus 48 Provinzen mit eigenen Einwohnern, Fabriken, Rohstoffen und eigenem Gelände
- [x] Die Summen des Landes sind unverändert
- [x] Alte Spielstände laden und laufen weiter
- [x] Eine viel mildere Regierung als üblich beginnt auch nach 1946 keinen Krieg von sich aus
- [x] Keine Regeln für einzelne Länder im Code
- [x] Exportierte Windows-Version startet in der CI
