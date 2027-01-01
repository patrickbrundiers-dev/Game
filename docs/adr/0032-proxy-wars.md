# 0032: Hilfe in fremden Kriegen

Status: Angenommen mit M20, 28.12.2026. Ergänzt [ADR 0016](0016-diplomacy.md) und [ADR 0030](0030-colonies-and-dependent-states.md).

## Vorbild

- Deutschland schickte ab November 1936 rund 100 Flugzeuge und 5.000 Mann nach Spanien, amtlich als „Freiwillige“, die regelmäßig abgelöst wurden
  ([Deutsches Historisches Museum](https://www.dhm.de/lemo/kapitel/ns-regime/aussenpolitik/legion-condor)). Italien schickte weit mehr, die Sowjetunion vor allem Waffen
  ([Wikipedia](https://en.wikipedia.org/wiki/Nationalist_Foreign_Volunteers)).
- Seit 1975 bekam in zwei von drei innerstaatlichen Konflikten eine Seite Hilfe von außen. Solche Hilfe verlängert und verschärft Kriege
  ([SIPRI Yearbook 2016](https://www.sipri.org/sites/default/files/SIPRIYB16c04sI.pdf)).
- Die Hilfe der USA in Afghanistan wuchs von 20 bis 30 Mio. Dollar im Jahr auf 630 Mio. im Jahr 1987 ([WorldAtlas](https://www.worldatlas.com/articles/what-was-operation-cyclone.html)).

## Entscheidung

- **Wem man hilft:** einem Land im Krieg oder einer Bewegung, also einem Land, das es noch nicht oder nicht mehr gibt, gegen seinen Herrscher. Nicht möglich sind
  Hilfe gegen Verbündete, für eigene Gegner und durch abhängige Staaten.
- **Geld und Waffen sind Anteile,** höchstens je 20 % der Steuern und der Fabrikarbeit für den Staat an einen Empfänger, zusammen höchstens 30 %. Waffen kosten den Helfer Arbeit und
  Material. Der Empfänger bekommt höchstens doppelt so viele, wie er sinnvoll lagert.
- **Freiwillige** sind vorhandene Divisionen oder Geschwader, eine je acht, höchstens sechs. Sie gehören dem Empfänger, behalten aber ihr Herkunftsland. Sie kämpfen mit dessen Technologien, bekommen
  keinen Ersatz, und ihre Verluste zählen in der Heimat. Endet der Krieg oder die Hilfe, kehren sie zurück.
- **Bewegungen** bekommen keine Truppen. Geld und Waffen lassen ihren Ruf nach Freiheit schneller wachsen, um so schwerer, je mehr Truppen der Herrscher dort hält.
- **Spannung statt Zufall.** Jede Hilfe hat einen Wert von 0 bis 1000, der monatlich mit ihrem Umfang steigt und ohne Hilfe sinkt. Ab 200 weiß die Gegenseite davon und merkt es sich.
  Bei 1000 enden Nichtangriffspakt und Garantie zwischen beiden. Der Computer greift dann an, wenn er deutlich überlegen ist und den Helfer erreicht.
- **Der Computer nutzt dieselben Befehle.** Nur Großmächte ohne eigenen Krieg und ohne Krise helfen, und zwar gegen Länder, die sie nicht mögen. Bewegungen
  unterstützen sie erst mit dem Beginn der Weltordnung im Szenario (1946). Keine Regel nennt ein Land.

## Alternativen

- Freiwillige als eigene Truppenart: einfacher, aber sie kämen aus dem Nichts und kosteten den Helfer nichts.
- Entdeckung durch Zufall: spannender, aber der Spieler könnte das Risiko nicht abschätzen.
- Bürgerkriege mit neuen Ländern: brauchen eine Aufteilung von Provinzen und Truppen und wären ein eigener Meilenstein.

## Folgen

- Spielstände bekommen Schema 17 mit der Tabelle `foreign_support` und dem Herkunftsland der Divisionen. Ältere laufen ohne Hilfen weiter. Das Szenario bleibt unverändert.
- Lieferungen kann niemand auf See abfangen.
- Sold und Nachschub der Freiwilligen trägt der Empfänger.
- Der Spanische Bürgerkrieg bleibt ein Ereignis, weil Spanien im Spiel nicht zerfällt.
