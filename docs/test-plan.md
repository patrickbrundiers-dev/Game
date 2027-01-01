# Testplan

| Testart | Projekt | Prüft |
| --- | --- | --- |
| Unit | je Modul `WorldDominion.<Modul>.Tests` | Verhalten eines Moduls |
| Integration | `WorldDominion.IntegrationTests` | Zusammenspiel mehrerer Module, mit echter SQLite-Datei |
| Architektur | `WorldDominion.Architecture.Tests` | Erlaubte Abhängigkeiten |
| Smoke | `build/smoke-test.ps1` in der CI | Godot-Projekt und exportierte EXE starten wirklich, spielen einige Tage, erklären Krieg, produzieren, speichern und laden |
| Determinismus | `WorldDominion.Simulation.Tests` | Gleiche Ticks, gleiches Ergebnis |
| Benchmarks | `benchmarks/WorldDominion.Benchmarks` | Kartenauswahl, Grenzen, Import und Laden, Marsch, Speichern, mit der echten Karte und bis zu 12.960 künstlichen Provinzen und 2.000 Divisionen, dazu ein Monat Krieg mit KI |

Der Client hat kein xUnit-Projekt, weil seine Klassen eine laufende Godot-Umgebung brauchen. Er enthält keine Spielregeln
und wird über den Smoke-Test geprüft.

## Geforderte Tests

| Thema | Meilenstein | Stand |
| --- | --- | --- |
| Simulationszeit | M0 | Kalender, Schaltjahr, Grenzen, Tick-Ablauf |
| Datenbankmigration | M0 | Neuanlage, Aktualisierung mit Daten, Abbruch, fremde und neuere Dateien |
| Deterministische Simulation | M0, erweitert in M2 | Aufteilung der Ticks ändert nichts, gleiche Befehle ergeben gleiche Spiele, auch über Speichern und Laden |
| Kartenimport | M1 | Bau aus Testgebieten, Lücken, Schnitte, falsche Eingaben, gleiche Ausgabe, Import und Laden |
| Provinz- und Länderzuordnung | M1 | Besitz ausgewählter Städte, Hauptstädte, gemeinsame Grenzen in der ausgelieferten Karte |
| Einheitenbewegung | M2 | Marschdauer, Wegsuche, Hindernisse, Datumsgrenze, abgelehnte Befehle, gesperrte Provinzen |
| Krieg und Kämpfe | M3 | Kriegserklärung, Frontbreite, Rückzug, Vernichtung, Besatzung, Befreiung, Kapitulation |
| Wirtschaft | M3, erweitert in M5 | Unterhalt, Auffrischung, Warteschlange, besetzte Fabriken, Güterketten, Mangel, Handel, Blockade, Fabrikbau, Haushalt, Rekruten, KI, Versorgung nach Entfernung, Einkesselung |
| Diplomatie | M4 | Kriegseintritt, Bindung an beide Seiten, Kündigung, Frieden, Durchmarsch, Befreiung, Verträge und Ziele des Szenarios, September 1939 auf der echten Karte |
| Armeegruppen und KI | M3 | Aufträge, Verteilung an der Front, Kriegsentscheidung nach Szenariodaten, gleicher Verlauf mit der echten Karte |
| See | M6 | Transport, Platz, Umkehr, Landung, Seegefecht, Blockade, Handel, Meerengen, Nachschub, Schiffbau, KI, Seegebiete der echten Karte |
| Darstellung | M7 | Abstand zu Grenzen, Löcher, gleichzeitige Berechnung, Zusammenfassen von Truppenmarken; Bilder und Shader nur über Smoke-Test und Bildschirmfotos |
| Start 1933 | M8 | Geplante Besitzwechsel, Verschiebung der Stunden in Datenbank und Spielständen, Beginn der Aufrüstung, Saargebiet bis 1935, Spieltage im Jahr 2200 |
| Forschung | M9 | Ausstoß, Preise, Ursprungsländer, Landesentwicklungen, Liste, Wirkungen, neue Truppentypen, Modernisierung, Laden mitten in der Forschung, ältere Spielstände, Aufbau des Baums, Vollständigkeit bis 2200 auf den echten Daten |
| Eigene Ziele der KI | M10 | Verhältnis mit Gründen, Verblassen, Rivalen, Bündnisse, Kriegsentscheidung, Ruhezeit, begrenzter Frieden, Rückkehr besetzter Länder, Garnisonen, gleicher Verlauf nach dem Laden |
| Luftwaffe | M11 | Verlegen, Platz auf Flugplätzen, Aufgaben, Reichweite, Erdkampf, Bomben und Reparatur, Abfangen, Begleitschutz, Angriff auf Schiffe, verlorene Flugplätze, Treibstoff, KI, gleicher Verlauf nach dem Laden, ältere Spielstände |
| Einwohner und Geld | M12 | Wachstum, Übergang zwischen Jahren, Besatzung, Gefallene, Platz für Fabriken, Ausgaben und Wirkung, leere Kasse, KI, gleicher Verlauf nach dem Laden, ältere Spielstände, fehlerhafte Daten |
| Gelände, Wetter, Festungen | M13 | Abzüge und Deckel, Marschdauer und Wegsuche, Jahresgang, Erholung, Flüsse, Bau, Eroberung, KI, Schwerpunkt, Sold vor Einkauf, fehlender Treibstoff, bekannte Orte der echten Karte, gleicher Verlauf nach dem Laden, fehlerhafte Daten |
| Friedenskonferenz, Ländervergleich | M14 | Frist, Verteilung, erlaubte Empfänger, Hauptstadt, Befreiung, Zahlungen, Abrüstung, Ende der Pflichten, KI, Entwurf des Spielers, gleicher Verlauf nach dem Laden, fehlerhafte Spielstände, Zahlen der Tabelle |
| Ereignisse, Weltzeitung | M15 | Datum, Zufall mit gleichem Startwert, Bedingungen, Partner, jede Folge, zu teure Antwort, Frist, KI, Folgeereignis, Ende der Verbesserungen, ältere und fehlerhafte Spielstände, Prüfung der Daten, Auswahl der Zeitung, Grammatik der Ländernamen |
| Schulden, Wirtschaftskrisen | M16 | Leihen, Grenze, Zinsen, Tilgen, selbständiges Leihen, unbezahlte Zinsen, Staatspleite im Frieden und nicht im Krieg, Verlauf und Folgen einer Krise, Bauprogramme und Sparkurs, Schulden und Handelspartner als Auslöser, Schonzeit, Startlage, Niederlage, KI, gleicher Verlauf nach dem Laden, ältere und fehlerhafte Spielstände, Prüfung der Daten |
| Innenpolitik | M17 | Gründe und Verlauf der Zufriedenheit, Leistung der Fabriken, Wahlen, Radikale, Neuwahlen, Krieg, Umstürze und ihre Grenzen, Maßnahmen und Kosten, Wechsel der Regierungsform, Kriegsmüdigkeit, Weltanschauung im Verhältnis, KI, Ereignisse, besiegte und befreite Länder, gleicher Verlauf nach dem Laden, ältere und fehlerhafte Spielstände, Prüfung der Daten, Startlage 1933 |
| Taktiken | M19 | Jede Wirkung in und außerhalb ihrer Lage, Schaden, Einschätzung vor dem Angriff, Erholung, Anzeige, Prüfung der Daten |
| Hilfe in fremden Kriegen | M20 | Geld, Waffen und ihre Grenzen, Freiwillige bei Ankunft, Verlusten und Rückkehr, Aufstände, Spannung und ihre Folgen, Verhalten des Computers, Speichern, alte Spielstände |
| Geteilte Provinzen | M23 | Umrechnung alter Spielstände: Besitz, Fabriken, Einwohner, Schäden, Bauten, Truppen und ihre Wege, neue Spielstände bleiben gleich, Städte der USA liegen im richtigen Bundesstaat |
| Absprachen | M22 | Wer wen bitten kann, Gründe für Absagen, Waffen für ein Jahr, gemeinsame Landung, Absage und Wortbruch, Ende mit dem Bündnis, Speichern, unmögliche Werte |
| Atomwaffen | M21 | Bau, Unterhalt, Bedingungen und Wirkung eines Einsatzes, Gegenschlag, Abfangen, Verstrahlung, Winter, Abschreckung, Verhalten des Computers, Speichern, unmögliche Werte |
| Savegame | M2, erweitert in M3 | Rundlauf, Ersetzen, Abbruch, beschädigte und widersprüchliche Dateien, Übernahme der Versionen 1 bis 4, unsichere Namen |

## Regeln

- Ein Meilenstein ist erst fertig, wenn die CI unter Linux und Windows grün ist.
- Jeder behobene Fehler bekommt einen Test, der ihn vorher nachstellt.
- Tests werden nicht abgeschaltet, um die CI grün zu bekommen.
