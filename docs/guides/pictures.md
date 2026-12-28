# Pictures

The module Media keeps every picture of every business. The Api never touches a file: whoever uploads sends it straight to the
store, and a Worker of Cloudflare makes the copies that people see.

```text
person  --POST /pictures-->  Api            an id, and an address to upload to that lasts ten minutes
person  --PUT the file-->    private bucket
module  --UsePictureV1-->    Media  --signed addresses-->  Worker: opens it, writes 512 and 128 points
Media   --copies-->          public bucket  --PictureReadyV1-->  module
```

| It is | When | Its files go |
| --- | --- | --- |
| Requested | Somebody asked for the address | The day after, unless a module uses it |
| Preparing | A module uses it | |
| Ready | Its copies are public | |
| Refused | The file is missing, is no picture, cannot be opened or is too big, or twenty minutes went by | The day after |
| Retired | No module uses it any more | Thirty days later, or the day after when nobody ever saw it |

A picture that somebody saw once is kept those thirty days however it ends, because somebody may have its address. Businesses that
are closed, suspended or archived are tidied like any other.

A business that is closed or suspended shows none of its pictures: the public copies are deleted and the private ones stay, so that
opening it makes them again. One that is erased loses them all, in both buckets, with a job of its own.

## The store

Two buckets that exist already, of this module alone:

- The private one keeps what was uploaded and its copies. Nobody reads it without a signature.
- The public one keeps the copies that are seen. Anybody reads one by one and nobody lists it.

Locally both are in SeaweedFS, and `just up` opens the public one. In production they are any S3-compatible store, such as R2, and
the settings are `Media__Store__*`. The public address is kept by whoever uses a picture, as in the profile and the card of a business:
changing it breaks every one there is. A mail carries its picture inside, and has no address of the store.
Browsers upload to the store, so the private bucket needs a CORS rule that lets the console `PUT` with `Content-Type` and
`If-None-Match`.

## The Worker

`deploy/cloudflare/pictures` is what opens the files, far from our network and our keys: a file made to break a decoder finds
nothing there. It holds no key of the store. Each call brings the address to read and the ones to write, signed for those files and
for minutes, and it refuses any address that is not of the store it was told about.

What it writes is the picture and nothing else: who took it, where and with what is left out, also the signature of a camera, which
Cloudflare would keep. What Cloudflare cannot make smaller comes back as it went, so what comes back is looked at too: no drawing
(SVG) and no animation is ever published.

`just up` runs it in the simulator of Cloudflare, on port 8787, and `just test-pictures` runs its tests. To deploy it, with an
account that has Images:

```sh
cd deploy/cloudflare/pictures
npx wrangler@4.177.0 deploy --var STORE:https://<account>.r2.cloudflarestorage.com
npx wrangler@4.177.0 secret put SECRET   # the value of Media__Worker__Secret
```

## When something fails

| What is seen | What it is |
| --- | --- |
| The alert `FrappeMediaPicturesFailing` | The Worker did not answer, or failed, for twenty minutes. Whoever uploaded was told, and may choose the same picture again. A broken file never raises it |
| `POST /pictures` answers 503 | The store does not answer. Whoever uses a picture is told within twenty minutes that it failed. What closing or opening a business had to do is tried for a quarter of an hour, and then it is a dead letter of `media`: a closed business is hidden the day after at the latest, and one that opened shows its pictures again once it is closed and opened, or that message is sent again |
| `POST /pictures` answers 409 or 429 | The business has 50 that nobody used, or asked for 500 in a day |
| A picture that is not seen, of a business that is open | Look for its id in the log of the Worker host, which says why each try failed, and in `media.pictures` |
