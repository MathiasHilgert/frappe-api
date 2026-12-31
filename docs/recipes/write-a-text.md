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

## The title of an error

Every error has a title, and so has each field that is wrong: a person reads it, in their language. The `detail`, which is what `Error` carries, stays in English
for a developer. Write the title in `<Module>ErrorTexts.resx`, in the Application project, under the code of the error:

```xml
<data name="widgets.widget.name_taken" xml:space="preserve">
  <value>Another widget has that name</value>
</data>
```

- The platform finds the file by its name: there is nothing to register.
- Every code has one, in English and in Spanish, also one that only a field carries. `ErrorTitleTests` finds the codes, and
  fails when one has no title and when a title has no code any more. It finds a code in a constant whose name ends in
  `Code`, in an `Error` and in a `new FieldError(…)`: hold it in one of these.
- It says what happened in one short sentence with no final full stop: no code, no name of a field and no value.
- It says no more than its code does. When one code covers two cases so that nobody can tell them apart, so does its title.
- The same thing is said with the same words in every module: look for it in the others first.
- The code is a constant whose name ends in `Code`, which is how the test finds it.
- The errors of the platform have theirs in `ProblemTitles.resx`, in `Frappe.Platform.Http`.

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
