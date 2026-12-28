# Use a picture

A person uploads a picture to Media and gives its id to your module. Your module tells Media that it uses it, and learns in
seconds where anybody can see it. There is no generator: copy the photo of a widget, in `tests/Reference/Widgets`.

| Piece | Example |
| --- | --- |
| The one that is seen, the one that is being prepared, and a number that grows with each choice | `Widget.Photo`, `Widget.NextPhoto`, `Widget.PhotoRevision` |
| The route that takes the id | `ChoosePhoto` |
| What is said to Media: `UsePictureV1`, and `RetirePictureV1` for the one that is not used any more | `PhotoKeeper` |
| Who takes the answers: `PictureReadyV1` and `PictureRefusedV1` | `ShowPhotoSubscriber`, `RefusePhotoSubscriber` |
| The words that say which one it is | `WidgetPhotos.UseOf`, `WidgetPhotos.WidgetOf` |

## Then

1. Name the use: the module and what it is, `businesses.logo`, and which one when there are several, `widgets.photo:<id>`. It
   comes back in the answer, and it is how your subscriber knows what is yours.
2. Keep what was seen until the new one is ready. Say meanwhile that another one is being prepared.
3. Drop the answers of the uses that are not yours, and those of a revision that is not the last: every module gets them all,
   in any order.
4. When the person goes back to the one that is still seen, wait for nothing: only the one that was being prepared is left. Asking
   for it again would delete it if it could not be prepared.
5. Send `RetirePictureV1` when another one takes its place, when the person takes it away, and for the one that was still being
   prepared when they changed their mind. What nobody retires stays public for good.

## Rules

- Never check that the picture exists. One that is not of the business, or that another use has, is answered as `missing`.
- One picture has one use. The same file in two places is uploaded twice.
- The addresses never change, so keep them. While the business is closed or suspended they show nothing, and Media does that by
  itself.
- A picture that was retired is seen for thirty days more, because somebody may have kept its address. Then its files go.
- `WithInline` brings a small PNG in the answer, for a mail. Ask for it only when it goes in one.
- Nothing of this is asked of Media while somebody waits: it is all messages.

How it is kept and prepared: [Pictures](../guides/pictures.md).
