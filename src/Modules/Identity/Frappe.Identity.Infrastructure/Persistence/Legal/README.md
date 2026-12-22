# Publishing the terms and the privacy policy

Whoever runs the platform writes these texts, in the table `identity.legal_documents`. The application only reads it,
and no deployment touches its rows. A new version is a new row, added as the owner of the database, `frappe_owner`:

```sql
INSERT INTO identity.legal_documents (kind, version, text, published_at) VALUES
('terms', '2027-03', jsonb_build_object(
    'es', $md$# Términos de uso

El texto, en Markdown.$md$,
    'en', $md$# Terms of use

The text, in Markdown.$md$
), '2027-03-01T00:00:00-03:00');
```

- `kind` is `terms` or `privacy`. Each one has versions of its own.
- `version` starts with a letter or a digit, and goes on with letters, digits, dots and hyphens, up to 32. It goes in
  the address of that version.
- The version in force is the last one published. With two at the same instant, it is the last one by name.
- `published_at` says its offset, `-03:00`. Without one it is read in the time zone of the session. Until that moment
  nobody sees the version.
- A text has any languages, and at least one. Whoever lacks theirs reads the more general one (`es` for `es-AR`), then
  English, then the first there is. A text only in `es-AR` is not found by somebody from Mexico: write `es`, and a
  regional one only where it says something else.
- The database refuses a row that could not be read: an empty text, a language that is not a tag, a text that is not one.

Never change a row that was published: people accepted those words. A correction is another version.

Version `0` of each is an example that says so. It is there until the first real one.
