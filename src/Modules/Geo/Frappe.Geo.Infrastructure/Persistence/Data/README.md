# Catalogue files

The Migrator brings the catalogue tables to what these files say, on every run. Changing the catalogue is changing a
file here, in a reviewed pull request. No code names a country, a level or a currency.

| File | Holds |
| --- | --- |
| `currencies.json` | Every currency, by ISO 4217 code: its decimals and its names |
| `languages.json` | Every language, by BCP-47 tag: its own name, its direction and its names |
| `countries/<code>.json` | One country, by ISO 3166-1 code: names, currencies, time zones and division levels |
| `divisions/<code>.tsv` | The divisions of that country, one per line |
| `localities/<code>.tsv` | The cities and towns of that country, one per line |
| `holidays/<code>.json` | The holidays of that country: categories, the official file's types, rules, corrections |

## A country

- `currencies` and `timeZones` list the default first. A time zone is an IANA name.
- `divisionKinds` go from the widest level to the narrowest. Their codes, in lower-case letters, are what `kind` holds
  in the divisions file. A level that leaves the file is retired.

## Its divisions

A division is a part of how the country divides itself: a province, a department, a municipality. A city is not one.

Tab-separated, with a header: `code`, `kind`, `name`, `parent`, `timeZone`.

- `code` is the country, a hyphen and the official code, in capitals. It is permanent: other modules store it.
- `parent` is a code of the same file, or empty.
- `timeZone` is set where it changes. A division without one takes its parent's, and at the top the country's default.
- A line that leaves the file is not deleted from the table: the row is marked retired, and its code is never given
  to anything else, whether a division or a locality.

## Its localities

A locality is a city or a town: what an address names. Every country has them, whatever its levels are, so they are
not a level. Which rows are localities is which file they are in.

Tab-separated, with a header: `code`, `name`, `division`, `government`, `timeZone`, `partOf`.

- `code` follows the rule of a division's code, and no division of the country has the same one.
- `division` is the narrowest division the locality is in. The divisions above that one hold it too.
- `government` is the division that governs it locally, when that is not one it is in; or empty.
- `timeZone` is set only when it differs from the one of its division.
- `partOf` is the locality it is a piece of, when its source counts it inside another one: a neighbourhood of a
  city, a town of a conurbation. It names a line of the same file, and a whole is never a piece of another.
- A line that leaves the file is not deleted from the table: the row is marked retired, and its code is never given
  to anything else, whether a division or a locality.

## Its holidays

The job `geo.refresh_holidays` builds the calendar of this year and the next two from this file, every hour.

- `categories` are the kinds of day the country has, with `dayOff` for the ones nobody works. A category that leaves
  the file is retired.
- `officialTypes` maps each type of the official file to a category. The country's official file is configured under
  `Geo:Holidays:Official:Paths:<code>`; a country with none has its holidays from its rules only.
- `rules` are the law: a key that never changes, a category, the date (`fixed`, `nth-weekday`, `easter`, `hebrew` or
  `islamic`), `move` (`to-monday` for a holiday the law moves) and `matches`, the names the official file gives it.
  A `hebrew` or `islamic` date falls only in the years the platform's calendar tables cover (the islamic one, 1901
  to 2076); outside them the official file is the only source of that day.
  Where the official file is published, it replaces the rules of its categories; elsewhere the rules are provisional.
  Only the days of those categories are: a day no official file speaks of, such as a commercial date, is never
  provisional, even in a provisional year.
- `reviewed` corrects a year by hand: a key with a date moves or adds it, a key with no date removes it. It has the
  last word.
- `accepted` lists the versions of an official file a person checked. The job refuses, and fails, a version that would
  change a day already past or take more than two future holidays away at once, until its version is added here. The
  failure names the version.
- The same job fails when the official source has not answered for two days.

## Sources

| Data | Source | License |
| --- | --- | --- |
| Divisions and localities of Argentina | [Georef](https://apis.datos.gob.ar/georef), read on 2026-12-17, adapted as below | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), Instituto Geográfico Nacional and INDEC |
| Time zone of each province | IANA tz database, `zone1970.tab` | Public domain |
| Holidays of Argentina | Laws 27.399 and 27.711, and the feriados published by the Ministerio del Interior | Public law |

How `divisions/AR.tsv` and `localities/AR.tsv` are adapted from Georef:

- A province, department or municipality is one line of the divisions; a locality is one line of the localities. The
  code is `AR-` and the `id` Georef gives it.
- A department and a municipality hang from their province. A locality is in its department.
- A locality names its municipality (`gobierno_local`) as its government when the municipalities file has it. 99
  localities have none and 189 name one that the file does not hold: those lines leave it empty.
- A locality is a part of its census locality (`localidad_censal`) when that is another line of the file: 631 are.
- The city of Buenos Aires is one more line, `AR-02000010`, in its province: Georef lists it among its census
  localities (`localidades-censales`, read on 2026-12-18) and not among its localities. Its 49 neighbourhoods are
  parts of it, as Georef says of them on that date.
