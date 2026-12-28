# Translate what a business writes

The name of a dish is written in one language and read in all. There is no generator: copy the description of a widget, in
`tests/Reference/Widgets`. The module that has the text keeps its translations; `Translations` only makes them.

| Piece | Example |
| --- | --- |
| The text, in the aggregate: a `TranslatedText` | `Widget.Description` |
| Its routes: the original, each language by hand, and what there is of each | `DescribeWidget`, `WriteTranslation`, `DeleteTranslation`, `GetDescription` |
| What it asks for when it changes | `DescriptionTranslator` |
| Who takes the answers | `KeepTranslationsSubscriber` |
| The button that translates now | `TranslateDescription` |

```csharp
public Result Describe(TranslatedText description)
{
    Description = description.Keeping(Description); // what a person translated stays, and says it is outdated
    return Result.Success;
}
```

## Then

1. Say what the text is and what surrounds it, in `TextToTranslate`: `Nombre de un plato en una carta`, with
   `Categoría: Entradas` and `Restaurante de cocina argentina`. Write both in the language of the text, as a short list.
   Without them "Entrada" is a door.
2. Choose the mode a new text starts with. The name of a brand or of a dish of the house is `Original`.
3. Give each text that changes on its own a subject of its own, that starts with the module: a newer request takes the
   place of the one that waits for the same subject.
4. Drop the answers of the subjects that are not yours: every module gets them all.

## Rules

- Never send a name, a mail, an address or anything else of a person, not even in what surrounds the text. It goes to a
  third party.
- Ask only for what `MissingFrom` says. What a person wrote is never replaced, so asking for it is paid for nothing.
- What can wait is a `TranslateTextsV1`. Its revision has to grow each time, and the version of the aggregate does it only
  when something changed. Ask for nothing when nothing did: the next change would carry the same revision and be ignored.
- A text that stops being translated on its own asks for no language, with an empty list. That withdraws what still
  waits, and nobody pays for it. A list that is `null` is every language. Send no text with it: what is taken away does
  not travel once more.
- A language that somebody writes a translation in, or turns off, is one that `IKnownLanguages.IsRead`. Nobody is shown any
  other, and a text would hold as many as somebody cares to send.
- What cannot wait goes through `ITranslationsFacade`, from a handler marked `[ExternalEffect]`, between two units of work.
- A language that is turned off with `TurningOff` is neither asked for nor shown, and keeps what it had for when it is
  turned on again. Its reader gets the original, never the text of a more general language.
- The answers of all the languages come at once. A handler that keeps them holds the row of the aggregate first, or most
  of them would be sent again. Copy `KeepProfileTranslationsHandler`.
- An answer is taken with `Accept`, or with `AcceptAsked` when a person pressed the button. Both leave out what no longer
  applies: do not check it again.
- Show the text with `For(current.Reader)`, and say its language with `LanguageFor`. See
  [Write a text of the system](write-a-text.md).
- A `TranslationFailedV1` says that a language will not come. Whoever reads gets the original meanwhile.
