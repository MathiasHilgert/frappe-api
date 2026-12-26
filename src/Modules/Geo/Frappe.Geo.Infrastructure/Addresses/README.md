# Address providers

Geo suggests addresses and turns the one chosen into an address with coordinates. It asks outside services, and it
keeps nothing of what is asked or answered: the module that uses an address stores it.

The two routes hang from the country, as everything of a country does:
`POST /v1/countries/{code}/address-suggestions` and `POST /v1/countries/{code}/address-resolutions`.

## How a request is answered

1. A country the catalogue does not have is not found, a 404 as under any route of a country. A country names its
   providers, in order, under `Geo:Addresses:Providers:<code>`; one of the catalogue with none answers
   `countryNotSupported`.
2. A provider that is not ready is skipped. Google is ready when it has a key. A country whose providers are all
   waiting for their key answers `providerUnavailable`.
3. Each call is counted before it is made, per day, operation and provider, for the whole platform. A provider at
   its cap is skipped. A call whose count could not be saved is not made, and the request fails: it is never told
   as `capReached`.
4. A provider that fails or takes longer than its `Timeout` hands over to the next one.
5. With no provider left the answer has no suggestions and a `reason`: `capReached` or `providerUnavailable`. It
   is never an error, so the address can still be typed by hand.

A suggestion's id starts with its provider's name. Only that provider resolves it: when it cannot, the answer says
`providerUnavailable`, `capReached` or `suggestionUnknown`, and no other provider is tried. An id is not signed:
one that names no provider of the country, or whose reference does not have the shape its provider gives, is
answered `suggestionUnknown` before anyone is called, and takes nothing from the cap. A signature would not protect
the cap: a signed id can be sent again, and the route of suggestions takes any text.

The answers are in the language of the request. The `session` of a form groups its requests for suggestions; a
resolution takes none, because the Geocoding API does not.

## The providers

| Name | Suggests with | Resolves with | Needs | Cap a day, per operation |
| --- | --- | --- | --- | --- |
| `google` | Places API (New), autocomplete | Geocoding API v4, by place id | `Geo:Addresses:Google:ApiKey` | 322 |
| `georef` | Georef, `POST /direcciones` | Georef, `POST /direcciones` | Nothing | 20,000 |

- **Google** was written from its documentation, and its two calls were checked against the real service on
  2026-12-18. The tests run against a server that answers as Google did then, its two errors included: a 400 with
  no reason for a place id it does not know, and a 400 with a reason for a key it does not take. Its key is a secret, set as `Geo__Addresses__Google__ApiKey` in
  the environment, and restricted to Places API (New) and Geocoding API.
- **Georef** is the address normaliser of Argentina's government. It places an address once it has a number, so a
  street alone is not suggested. It knows no postal code. It knows Argentina alone: named by another country, it
  answers as out of reach. Its localities carry the official codes the catalogue
  uses, so the locality of its addresses is the one of the catalogue whenever the catalogue has it. Georef
  answers one census locality for the whole City of Buenos Aires, which the catalogue lists as one locality with
  its neighbourhoods as its pieces.
- The locality of an address comes as a list of localities shows it: its code and name, the divisions above it
  from the nearest one, its government and the locality it is a piece of. Nothing else is asked to show where an
  address is.
- Google speaks in names. Its locality is matched to the catalogue only when exactly one locality of that name is
  under the division of that name; otherwise the address has no locality. A piece of a locality that has the name
  of its whole is not a second one: the whole is the one meant.
- 322 calls a day stay within Google's 10,000 free calls a month per operation, in a month of 31 days.

## Limits

- One origin makes at most `Api:MeteredRateLimit:PermitLimit` requests in any minute, 30 in the Api host, and at most
  `Api:MeteredRateLimit:DailyPermitLimit` in a day in UTC, 100 in the Api host, over the two routes together. Both are
  this module's own: the metered routes of another module take nothing from them. They are counted once for every
  replica. An origin is the address of the caller, as the proxies named in `Api:TrustedProxies` forward it, or its
  /64 when the address is IPv6; with a session it is the user. While Valkey is out of reach each replica counts the
  minute on its own and nobody counts the day; the cap of each provider still holds, since it is in the database.
- A call is counted before it leaves, and a provider is asked once per request: the retries every outside call gets
  by default are taken off these clients, so the count of the day is the calls that left. A call that fails is
  counted too: it may have been billed. The next provider of the chain is the second try.
- The alert `FrappeGeoAddressCapNear` fires when calls pass 80% of a provider's cap of the day.
- The text and the key never travel in a URL: URLs reach access logs and traces. The text goes in a body and the key
  in a header. The id Google gives a place does travel in one, to the Geocoding API, which takes it nowhere else.
  That id stands for an address, so its call is logged and traced by the shape of its path,
  `v4/geocode/places/{place}`, and the id is in no log and no trace of ours.
- A provider is reached over `https` only, and a redirect is not followed: a host that is configured otherwise does
  not start.

## Adding a provider

Write a gateway that implements `IAddressProvider` behind a port of its own, register it in `GeoModule` as the two
above, and name it in the countries that use it. Nothing else changes.
