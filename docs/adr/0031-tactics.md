# 0031: Taktiken im Forschungsbaum

Status: Angenommen mit M19, 28.12.2026. Ergänzt [ADR 0021](0021-research.md).

## Entscheidung

- **Taktiken sind Technologien** in einem neunten Zweig, `Tactics`. Sie nutzen dieselbe Forschung, dieselben Preise und dieselben Regeln für Ursprungsländer
  und Landesentwicklungen. Es gibt keine eigene Währung und keine Sonderregel für ein Land.
- **Sie wirken nur in ihrer Lage.** Fünf neue Arten von Wirkungen gelten für das ganze Land statt für eine Truppengattung:

| Wirkung | Lage |
| --- | --- |
| `Recovery` | Eine Division kämpft nicht und findet schneller zu ihrer Ordnung |
| `CombinedArms` | Mindestens zwei Arten Landtruppen greifen gemeinsam an |
| `Encirclement` | Der Angriff kommt aus mehreren Provinzen, je weiterer Richtung, höchstens drei |
| `Pack` | Mehrere eigene Geschwader kämpfen zusammen, je weiterem Geschwader, höchstens fünf |
| `Outnumbered` | Es verteidigen weniger Divisionen, als angreifen |

- **Eine Rechnung für Kampf und Vorhersage.** `BattleSituation` beschreibt die Lage. Der Kampf, die Anzeige und die Einschätzung des Computers vor einem Angriff
  nutzen sie, deshalb bezieht er seine Taktiken ein.
- **Nur Technologien lehren Taktiken.** Ereignisse und Parteien können diese Wirkungen nicht geben, die Prüfung der Daten lehnt das ab.
- **Taktiken stehen im Baum beieinander,** auch die eines einzelnen Landes.

## Alternativen

- Einfach mehr Angriff und Abwehr: weniger Aufwand, aber Taktik und Waffe wären dasselbe, und wie man die Truppen führt, wäre gleichgültig.
- Eine Doktrin, die man aus mehreren Pfaden wählt: schließt andere Pfade aus. Das passt nicht zu Ländern, die ihre Lehren im Lauf der Zeit übernahmen.

## Folgen

- Kein neues Format für Szenario, Datenbank oder Spielstand. Arten von Wirkungen stehen dort als Text. Alte Spielstände laufen weiter, ihre Länder holen die
  neuen Technologien nach.
- Kein vorhandener Eintrag setzt eine Taktik voraus, sonst wären alte Spielstände ungültig.
- Die Werte sind klein, weil Deutschland und die Sowjetunion im Osten etwa gleich stark bleiben sollen.
