# Write a text of the system

A text of the system is one the code says: the title of an error, a mail, a fixed label. What a business writes, such as
the name of a dish, is not one: it is a `TranslatedText` in the database, with its original, who wrote each translation
and whether it is outdated: see [Translate what a business writes](translate-a-text.md). A catalogue somebody reviewed
in every language at once, such as countries, is a `LocalizedText`.

What a business writes is read in more languages than the system speaks: take the one of `ICurrentLocale.Reader`, and cache
it under `CacheKeys.ForReader`. A new language of the catalogue is added to `Localization:Content` in the Api.

There is no generator. Put the texts next to the class that says them, in files that end in `Texts`:

| File | Holds |
| --- | --- |
| `BackupNamedTexts.resx` | English. Every text is here |
| `BackupNamedTexts.es.resx` | The Spanish of every country, with "tú". Every text is here too |
| `BackupNamedTexts.es-AR.resx` | Only what that country says in another way. One that says nothing else, such as `es-MX` here, has no file |

The build makes a class of the English one. Say in which language you read it:

```csharp
var texts = Texts.Of(BackupNamedTexts.ResourceManager, locale);
texts.Get(nameof(BackupNamedTexts.Title), technician);
```

## Rules

- No text of the system is written in C#, and none in the database. The terms and the privacy policy are not one: whoever
  runs the platform writes and publishes them.
- A language that lacks a text takes it from the more general one, and at last from English. Somebody from Colombia reads
  `es`.
- A language with no file at all is English whole, with its dates and its numbers. What says which language it is in, such as
  the `lang` of a mail, says `texts.Locale`.
- Values go in as `{0}`, and every language uses the same ones.
- The language is the one of the request, `ICurrentLocale`, or the one kept for the person when nobody is asking.
- A new language of the platform is added to `Localization:Supported` in the Api, and to `SystemTextTests`.
