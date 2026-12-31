# Send a mail

There is no generator. Copy `NameBackup`, in `tests/Reference/Widgets`: everything of one mail is in one folder.

| Piece | Example |
| --- | --- |
| The message, which carries ids and nothing else | `BackupNamedNotification` |
| What turns the domain event into it | `BackupNamedNotificationPublisher` |
| Who is told, read when the mail is about to leave | `BackupNamedComposer` |
| The mail: its design, whole, with its CSS | `BackupNamedMail` |
| [Its texts](write-a-text.md), a file per language | `BackupNamedTexts.resx` |
| Its images, as PNG | `wrench.png` |

## Then

1. Write the text of the mail too, and not only its design: it is what many people read.
2. Run the tests of the module, or `just up` and look at the mail in http://localhost:8025.

## Rules

- A mail holds its design whole, as `NameBackup` does, or the mails of a module share one and each brings its words: a
  record in its `Mails` folder with the logo, the CSS and the frame. Copy `BusinessMail` or `BranchMail`. Two modules
  share none, and there is no template engine.
- The design is an `Html.Of($$"""...""")`. Whatever goes in a hole is encoded: what somebody typed is only text between
  tags and in an attribute with quotes, and nowhere else. A value in an address goes through `Uri.EscapeDataString`, and
  the address starts with one of ours. Nothing somebody typed goes in CSS.
- A name that somebody typed goes through `Unlinked.Of`, also in the subject: one such as `gana.com` would be made a link.
- Write the CSS in a `style` element, with classes. The platform copies it into each tag before sending. Only
  the `@media` rules stay where they are, and they need `!important` to win over what was copied. Any other rule no tag
  can carry, such as `:hover`, goes inside `@media all`, or it is lost. Some clients, such as Gmail, ignore the dark mode.
- Never use a `<link>`: the platform would fetch it while it sends.
- An image is an `EmbeddedResource` and is shown as `<img src="cid:wrench">`. SVG and images inside the design are not
  shown everywhere.
- A mail about somebody with no business is a [global private message](publish-an-integration-event.md#an-event-of-no-business).
- A button that opens the console asks `ConsoleOptions.At` for its address, behind a port of the module that names its
  pages, as `ConsoleLinks` of Identity does. The module says `LinksToConsole()`: `Console:Address` is one setting for all
  of them, and no host starts without it. A secret in an address goes after its `#`, which no server ever sees.
- A mail that says where to write when something is wrong asks `ConsoleOptions.Support`, behind the same port:
  `Console:Support` is the one address of support.
- The composer only reads: it can run again for the same mail.
