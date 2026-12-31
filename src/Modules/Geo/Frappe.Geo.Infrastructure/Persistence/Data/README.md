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

Tab-separated, with a header: `code`, `name`, `division`, `government`, `timeZone`, `partOf`, `centre`.

- `code` follows the rule of a division's code, and no division of the country has the same one.
- `division` is the narrowest division the locality is in. The divisions above that one hold it too.
- `government` is the division that governs it locally, when that is not one it is in; or empty.
- `timeZone` is set only when it differs from the one of its division.
- `partOf` is the locality it is a piece of, when its source counts it inside another one: a neighbourhood of a
  city, a town of a conurbation. It names a line of the same file, and a whole is never a piece of another.
- `centre` is its middle on the map, as its source gives it: the latitude, a comma and the longitude, in degrees
  (`-34.6037,-58.3816`). Empty when the source has none.
- A line that leaves the file is not deleted from the table: the row is marked retired, and its code is never given
  to anything else, whether a division or a locality.

## Its holidays

The job `geo.refresh_holidays` builds the calendar of this year and the next two from this file, every hour.

- Every name is in every language of `languages.json`, or in the general one of a regional: `pt` is read in Brazil too, and
  `pt-BR` is there only when Brazil says it another way. A day that only the official file knows keeps the name it has there.
- `categories` are the kinds of day the country has, with `dayOff` for the ones nobody works and
  `commercial` for the ones people buy, which are false when they are left out. A category that leaves
  the file is retired.
- `officialTypes` maps each type of the official file to a category. The country's official file is configured under
  `Geo:Holidays:Official:Paths:<code>`; a country with none has its holidays from its rules only.
- `rules` are the law: a key that never changes, a category, the date (`fixed`, `nth-weekday`, `easter`, `hebrew` or
  `islamic`), `move` (for a holiday the law moves) and `matches`, the names the official file gives it.
  A `hebrew` or `islamic` date falls only in the years the platform's calendar tables cover (the islamic one, 1901
  to 2076); outside them the official file is the only source of that day.
  Where the official file is published, it replaces the rules of its categories; elsewhere the rules are provisional.
  Only the days of those categories are: a day no official file speaks of, such as a commercial date, is never
  provisional, even in a provisional year.
- A rule with a `division` is a holiday of that province or local government only, and it keeps a calendar of its own.
  No official file speaks for a division, so the rule is all there is: it names its `source`, the `law` and the `url`
  of the text that was read. Its days are never provisional and its calendar is a `reviewed` one. A calendar of a
  division holds what could be read in a law, and no more. A division can be a first-level one or a local
  government. One that no rule and no correction names has no calendar, and an answer says so: it is never shown as
  a place with no holidays. When its last rule leaves the file, the job announces each day as removed and marks its
  calendars from this year on as retired. They come back, at a later version, if a rule does. A division with a day
  that is known and cannot be written as a rule keeps no calendar either.
- `move` is `to-monday` (Argentina, law 27,399), `to-monday-or-friday` (La Pampa, law 643) or `off-weekend` (Tierra
  del Fuego, law 1082).
- `reviewed` corrects a year by hand, of the country or of a `division`: a key with a date moves or adds it, a key
  with no date removes it. It has the last word. A correction names the place its holiday is of, and a day it adds
  to a division names its `source` too.
- `accepted` lists the versions of an official file a person checked. The job refuses, and fails, a version that would
  change a day already past or take more than two future holidays away at once, until its version is added here. The
  failure names the version.
- The same job fails when the official source has not answered for two days.

## Holidays of provinces and capitals that are not in the file

Read on 2026-12-17. Each one stays out until it can be written as a rule with the text of its law:

| Place | Day | Why it is left out |
| --- | --- | --- |
| Chubut | 28 July, 30 April, 3 November, 13 December | Ley I N° 857 moves three of them by a decree of each year, so the province keeps no calendar |
| Santa Cruz | 27 July, 16 August, 27 October, 7 December | A page cites each law; no law text could be read, and two numbers disagree |
| Córdoba (city) | 30 September | Ley 6326 is cited by a municipal resolution; its text could not be read |
| Neuquén (city) | 12 September | Ordenanza 8925 is cited by the municipal site; its text could not be read |
| Corrientes (city) | 3 April | Ley 6494 is cited by a municipal page; its text could not be read |
| Resistencia | 27 August | Decreto 1176/96 is cited by a page that is not official |
| Neuquén, Río Negro | 27 June, public administration | Ley 1708 and Decreto 376/19 are cited; their texts were not read |
| Santiago del Estero | 27 April | Ley 5.541 is cited; its text was not read |
| Formosa | 8 April | The calendar of its courts lists it; the page could not be opened |
| Buenos Aires, Ciudad Autónoma de Buenos Aires, Misiones, Córdoba, Santa Fe, Corrientes | | No standing law of a day of the whole province was found |
| The capitals with no rule | | No standing ordinance was found: their days are decreed each year |

## Sources

| Data | Source | License |
| --- | --- | --- |
| Divisions and localities of Argentina | [Georef](https://apis.datos.gob.ar/georef), read on 2026-12-17, adapted as below | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), Instituto Geográfico Nacional and INDEC |
| Time zone of each province | IANA tz database, `zone1970.tab` | Public domain |
| Holidays of Argentina | Laws 27.399 and 27.711, and the feriados published by the Ministerio del Interior | Public law |
| Holidays of provinces and capitals | The law, decree or ordinance each rule names in its `source` | Public law |

How `divisions/AR.tsv` and `localities/AR.tsv` are adapted from Georef:

- A province, department or municipality is one line of the divisions; a locality is one line of the localities. The
  code is `AR-` and the `id` Georef gives it.
- A department and a municipality hang from their province. A locality is in its department.
- A locality names its municipality (`gobierno_local`) as its government when the municipalities file has it. 99
  localities have none and 189 name one that the file does not hold: those lines leave it empty.
- A locality is a part of its census locality (`localidad_censal`) when that is another line of the file: 631 are.
- `centre` is the `centroide` of the locality, or of the census locality with its code, read on 2026-12-29 and rounded to five
  decimals, which is about a metre. 40 of our lines have none there, and leave it empty.
- The city of Buenos Aires is one more line, `AR-02000010`, in its province: Georef lists it among its census
  localities (`localidades-censales`, read on 2026-12-18) and not among its localities. Its 49 neighbourhoods are
  parts of it, as Georef says of them on that date.
