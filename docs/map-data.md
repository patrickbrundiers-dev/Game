# Kartendaten

Entscheidungen: [ADR 0008](adr/0008-map-data.md), [ADR 0009](adr/0009-map-geometry-and-rendering.md).
Herkunft und Lizenz: [Daten und Lizenzen](DATA_AND_LICENSES.md).

## Dateien

| Datei | Rolle |
| --- | --- |
| `data/scenarios/world-1933.source.json` | Von Hand gepflegt: Länder und Zuordnung |
| `src/WorldDominion.Client/scenarios/world-1933.json` | Erzeugt, wird mit dem Spiel ausgeliefert. Nicht von Hand ändern. |

## Karte neu bauen

1. Die beiden GeoJSON-Dateien von den Adressen in `source.url` und `lakes.url` laden. Der Bau prüft ihre SHA-256-Summen.
2. Bauen, das dauert rund 80 Sekunden:

```
dotnet run -c Release --project src/WorldDominion.MapTools -- build-map data/scenarios/world-1933.source.json <gebiete.geojson> <seen.geojson> src/WorldDominion.Client/scenarios/world-1933.json
dotnet run -c Release --project src/WorldDominion.MapTools -- validate-map src/WorldDominion.Client/scenarios/world-1933.json
```

## Aufbau der Zuordnung

| Abschnitt | Bedeutung |
| --- | --- |
| `countries` | Länder mit ID, Namen, Regierungsform, Hauptstadt, Farbe, Einwohnern in Tausend (ohne die unter `populations` genannten Provinzen), und Ausrichtung der Wirtschaft (`economy`), dazu `aggression` und `expansionFrom` für die KI, bekanntes Wissen zu Beginn (`knownUntil`) und starke Zweige der Forschung (`strengths`) |
| `treaties` | Verträge: `alliance`, `guarantee` (der erste garantiert den zweiten) oder `nonAggression`, mit `from` und `until`. Ohne `from` gelten sie von Beginn an. |
| `transfers` | Provinzen, die an einem Tag im Frieden den Besitzer wechseln. Es geschieht nur, wenn der bisherige Besitzer sie dann noch hält. |
| `goals` | Wen die KI eines Landes ab wann erobern will |
| `order` | Ab wann Länder statt dieser Pläne eigene Ziele verfolgen (`from`) und wie viele Großmächte es gibt (`greatPowers`). Darf `null` sein |
| `industry` | Fabriken je Provinz |
| `populations` | Einwohner in Tausend für einzelne Provinzen, vor allem Kolonien. Auf die übrigen verteilen sich die Einwohner des Landes nach Fläche und Fabriken. |
| `populationRegions` | Gebiete mit gleichem Wachstum: heutige Staaten (`areas`, Ländercodes) und neue Einwohner je 100.000 und Jahr für einzelne Jahre (`growth`) |
| `land` | Geländearten (`terrains`), Wirkung von Schlamm und Schnee (`weathers`), Regeln für Flüsse (`riverPenalty`) und Festungen (`fortification`), Festungen zu Beginn (`fortifications`), Grenzen an großen Flüssen (`rivers`) und je Provinz Geländeart und zwölf Monate (`provinces`: D trocken, M Schlamm, S Schnee) |
| `colonies` | Länder, die aus Kolonien entstehen können: Beginn der Bewegung (`from`), geschichtliches Jahr (`until`) und Heimatprovinzen |
| `dependencies` | Abhängige Staaten zu Beginn mit Selbstständigkeit von 0 bis 1000 (`autonomy`) |
| `goods` | Güter mit Preis (nur Rohstoffe), Arbeit und Vorprodukten |
| `deposits` | Förderung je Tag, nach Rohstoff und Provinz |
| `factory` | Arbeit und Material für eine neue Fabrik |
| `unitTypes` | Arten von Divisionen mit Symbol, Tagesleistung, Angriff, Verteidigung, Aufstellung in Fabriktagen, Soldaten, Ausrüstung und Tagesbedarf, dazu Schutz (`protection`), nötige Technologie (`requires`) und Nachfolger (`successor`) |
| `technologies` | Technologien mit Zweig, Jahr, Preis, Voraussetzungen (`requires`), Wirkungen (`effects`) und Ursprungsländern (`origins`). Mit `national` stehen sie nur diesen offen. Siehe [Herkunft](technologies.md). |
| `divisions` | Aufstellung zu Beginn, Geschwader in Seegebieten. Die Nummer ergibt sich aus der Reihenfolge, neue Einträge kommen ans Ende. |
| `seas` | Seegebiete mit Name, Mittelpunkt (`centre`), Nachbarn (`links`) und Umrissen (`rings`). Land wird beim Bau ausgeschnitten, Häfen ergeben sich aus der Küste. |
| `straits` | Meerengen zwischen zwei Seegebieten und die Provinzen, die sie bewachen (`guards`) |
| `rules` | Grundregel je heutigem Staat (`source`, Ländercode): Besitzer 1933 und Aufteilung: `unit` (jedes Gebiet eine Provinz), `region` (nach Region zusammengefasst) oder `none` (eine Provinz). `wasOneProvince` gilt für Staaten, die in früheren Fassungen eine einzige Provinz waren, damit alte Spielstände weiterlaufen |
| `overrides` | Fasst einzelne Gebiete (ISO 3166-2) oder Regionen zu einer Provinz zusammen und geht den Regeln vor |
| `cuts` | Trennt den Teil eines Gebiets innerhalb eines Rings ab, etwa Danzig oder die Karelische Landenge |
| `names` | Deutsche Namen, die von der Quelle abweichen |
| `exclude` | Nicht enthaltene Gebiete, etwa die Antarktis und einzelne Kleinstinseln |

## Gelände, Flüsse und Wetter neu bestimmen

Nötig nur, wenn sich Provinzen ändern. Gebraucht werden Python mit `numpy`, `scipy` und `Pillow` und derselbe Datenordner wie unten.

1. `python build/map/fetch_land.py <Daten>` lädt Höhenkacheln und Wetterdaten, etwa 1 GB.
2. `NE2.tif` und `rivers.geojson` wie unten beschrieben in den Ordner legen.
3. `python build/map/land.py <gebautes Szenario> <Quelle> <Daten>` schreibt `rivers` und `provinces` in etwa 70 Sekunden. Danach die Karte neu bauen.
   Neue Provinzen brauchen vorher einen vorläufigen Eintrag, sonst bricht der Bau ab.

## Geländebilder neu malen

Nötig nur, wenn sich Küsten, Seen oder die Projektion ändern. Gebraucht werden Python mit `numpy`, `scipy` und `Pillow`, Node.js mit
Playwright und ein leerer Datenordner mit etwa 1 GB Platz.

1. `python build/art/fetch_elevation.py <Daten>` lädt rund 3.100 Höhenkacheln.
2. [Natural Earth 2 mit Bodenbedeckung, 1:10m, hohe Auflösung (`NE2_HR_LC`)](https://www.naturalearthdata.com/downloads/10m-raster-data/) als `NE2.tif`
   und die Flüsse 1:10m aus Natural Earth 5.1.2 als `rivers.geojson` in denselben Ordner legen.
3. `python build/art/bake_terrain.py src/WorldDominion.Client/scenarios/world-1933.json <Daten> src/WorldDominion.Client/Art/terrain` malt
   beide Bilder in etwa anderthalb Minuten.

Truppenmarken, Flaggen und Oberfläche: `node build/art/bake_symbols.js <Ordner des npm-Pakets three> <Symbole>`, danach
`node build/art/bake_ui.js <Szenario> <Symbole> src/WorldDominion.Client/Art`. Flaggen stehen als Formen in `build/art/flags.js`. Länder ohne
Eintrag zeigen ihre Kartenfarbe.

## Was der Bau prüft

Unbekannte Länder, Gebiete ohne Regel, Einträge ohne Wirkung und falsche Prüfsummen brechen ab. Lücken unter 0,01 Quadratgrad
werden geschlossen, Überlappungen aufgelöst. Danach muss die Karte eine gültige Flächendeckung sein: Nachbarn teilen exakt
dieselben Punkte. Beim Lesen prüft das Spiel außerdem IDs, Verweise, Besitz und Koordinaten.

## Bekannte Vereinfachungen

Die Staatsgrenzen sind für ein Spiel aufbereitet und kein historisches Referenzwerk.

- Provinzen folgen oft heutigen Verwaltungsgrenzen, zum Beispiel in Deutschland, Rumänien und der Tschechoslowakei.
- Die selbst gezeichneten Schnittlinien sind wenige Punkte lang und daher auf einige Kilometer genau.
- Nicht getrennt: Petseri und Abrene (heute Russland, damals Estland und Lettland), Spanisch-Marokko (bei Frankreich),
  Zara (bei Jugoslawien) und Britisch-Kamerun.
- Der Sandschak Alexandrette gehört 1933 zum französischen Mandat Syrien.
- Das Saargebiet hat die Grenzen des heutigen Saarlands und ist damit etwas zu groß.
- Jehol gehört schon zu Mandschukuo. Die Besetzung begann erst Ende Februar 1933.
- Neufundland gehört zu Großbritannien, obwohl es 1933 noch ein eigenes Dominion war.
- Der Chacokrieg zwischen Bolivien und Paraguay und der japanische Vorstoß in Nordchina 1933 fehlen.
- Kolonien, Mandate und Protektorate gehören der verwaltenden Macht. 73 von ihnen können eigene Länder werden. Britisch-Somaliland, Eritrea und sehr
  kleine Inseln bleiben Kolonien, Bangladesch gehört zu Pakistan und Singapur zu Malaysia.
- Neue Länder folgen den Provinzen von 1933, nicht immer den heutigen Grenzen. Die Daten der Unabhängigkeit sind für Afrika und die britischen
  Kolonien nachgeschlagen, die übrigen stammen aus Allgemeinwissen.
- Vatikanstadt und Monaco fehlen, weil sie zu klein zum Anklicken sind.
- Chinas Machtbereiche der Kriegsherren sind nicht dargestellt.
- Zuordnung und Namen stammen aus Allgemeinwissen, eine Prüfung gegen historische Karten steht aus.

## Provinzen der USA

- Einwohner je Bundesstaat nach der [Volkszählung von 1930](https://en.wikipedia.org/wiki/1930_United_States_census), auf die bisherige Summe des Spiels umgerechnet.
- Fabriken je Großregion nach der Wertschöpfung der Industrie von 1929
  ([Handbook of Regional Statistics, Joint Economic Committee](https://www.jec.senate.gov/reports/81st%20Congress/Handbook%20of%20Regional%20Statistics%20(38).pdf)).
  Die Verteilung auf die Staaten innerhalb einer Region ist geschätzt.
- Erdöl, Kohle und Eisenerz sind nach Allgemeinwissen verteilt, die Summen sind unverändert.
- Gelände, Wetter und 28 Flussgrenzen sind wie bei allen Provinzen berechnet. Wyoming gilt dadurch als Wüste.
- Maryland und Delaware enthält auch Washington. Connecticut und Rhode Island sind zusammengefasst.
- Landdivisionen haben die USA zu Beginn nicht, siehe unten.

## Aufstellung der Divisionen

- Nummern und Standorte stammen aus Allgemeinwissen und sind nicht gegen Quellen geprüft.
- Enthalten ist nur ein Teil: aktive Heeresverbände der fünf spielbaren Länder und eine vereinfachte Aufstellung für 23 weitere,
  keine Kolonialtruppen und keine Reserven. Ohne Landdivisionen beginnen unter anderem die USA, Japan und China.
  Bei Frankreich, Polen und der Sowjetunion fehlen vor allem Kavallerieverbände.
- Verbände anderer Größe, etwa die 1. Kavalleriebrigade oder sowjetische Mechanisierte Korps, zählen als eine Division.
- Die Reichswehr hat sieben Infanterie- und drei Kavalleriedivisionen. Entmilitarisierte Gebiete kennt das Spiel nicht.
- Italiens fünf Kolonialdivisionen und die Fabrik in Eritrea stehen für den Aufmarsch bis 1935, die kaiserliche Garde für das Heer Äthiopiens.
- Vertragsdaten und Kriegsziele stammen aus Allgemeinwissen. Verträge mit Bedingungen fehlen, etwa die Kleine Entente, der Balkanpakt, das
  polnisch-rumänische Bündnis und die Beistandspakte der Sowjetunion mit Frankreich und der Tschechoslowakei.
- 88 Fluggeschwader zu je etwa 120 Flugzeugen. Die Zahlen für Großbritannien (850), Frankreich (1.650), die USA (1.000 bis 1.100) und die
  Sowjetunion (1.300 bis 1.500) folgen einer [Antwort im britischen Unterhaus vom 20.02.1934](https://api.parliament.uk/historic-hansard/written-answers/1934/feb/20/air-forces-comparative-strengths),
  alle übrigen sind Schätzungen. Verteilung auf Typen und Flugplätze ist erfunden. Deutschland hat 1933 keine Luftwaffe.
- Tagesleistung, Kampfwerte, Kosten, Fabriken und KI-Werte sind Spielwerte und keine historischen Angaben.
- Das Wachstum von 1950 bis 2100 stammt aus den World Population Prospects 2024 der Vereinten Nationen, mittlere Variante, als
  Durchschnitt je Jahrzehnt ([Herkunft](DATA_AND_LICENSES.md)). Das Wachstum bis 1950 ist geschätzt und nur an den Summen der Erdteile
  geprüft. Von 2095 bis 2150 läuft es als eigene Annahme gegen null.
- Die Fabriken sind gegenüber 1936 geschätzt verringert, die Einwohner mit geschätztem Wachstum zurückgerechnet.
- Einwohnerzahlen, Fördermengen und die Zahl der Geschwader sind gerundete Schätzungen aus Allgemeinwissen, die Mengen zusätzlich für
  das Gleichgewicht angepasst.
