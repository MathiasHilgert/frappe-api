# Changelog

One version for the whole monolith. release-please writes this file from the titles of the merged pull requests.

## [0.11.1](https://github.com/MathiasHilgert/frappe-api/compare/v0.11.0...v0.11.1) (2027-01-02)


### Fixes

* **branches:** end a last day at one instant, and give the tags of a branch a table ([#190](https://github.com/MathiasHilgert/frappe-api/issues/190)) ([ea749de](https://github.com/MathiasHilgert/frappe-api/commit/ea749de850b2d6c991954587477af8c79a33cb77))
* **media:** hide a picture that is prepared twice when its business closed in between ([#189](https://github.com/MathiasHilgert/frappe-api/issues/189)) ([022c03d](https://github.com/MathiasHilgert/frappe-api/commit/022c03dd6ff63a105adaa34cafdb3db34a03c152))

## [0.11.0](https://github.com/MathiasHilgert/frappe-api/compare/v0.10.0...v0.11.0) (2027-01-02)


### ⚠ BREAKING CHANGES

* **branches:** give what a branch tells of itself a profile of its own ([#185](https://github.com/MathiasHilgert/frappe-api/issues/185))

### Features

* **branches:** give what a branch tells of itself a profile of its own ([#185](https://github.com/MathiasHilgert/frappe-api/issues/185)) ([9f903b3](https://github.com/MathiasHilgert/frappe-api/commit/9f903b3dcfcdeeef62239914ad15f79d846916a4))


### Fixes

* **caching:** read tuples whole, and tie holiday calendars to their division ([#188](https://github.com/MathiasHilgert/frappe-api/issues/188)) ([9a1686b](https://github.com/MathiasHilgert/frappe-api/commit/9a1686b1370bd5f42b58263342f6e5abc2a7ba94))

## [0.10.0](https://github.com/MathiasHilgert/frappe-api/compare/v0.9.1...v0.10.0) (2027-01-01)


### Features

* **identity:** tell the owner of an address that another account asks for ([#179](https://github.com/MathiasHilgert/frappe-api/issues/179)) ([2e9a96e](https://github.com/MathiasHilgert/frappe-api/commit/2e9a96eeae49381d72880d7f2865efe0d59291e6))


### Fixes

* **businesses:** say in the contract how long the address of an invitation may be ([#180](https://github.com/MathiasHilgert/frappe-api/issues/180)) ([956f1a8](https://github.com/MathiasHilgert/frappe-api/commit/956f1a8eb6494f3ac5d28a4a34d11e421ea2531c))
* **platform:** refuse addresses that no mail reaches, and say what comes before undoing a theft ([#174](https://github.com/MathiasHilgert/frappe-api/issues/174)) ([04d623e](https://github.com/MathiasHilgert/frappe-api/commit/04d623e5874594b98fca1abba012b4243ea488dc))
* **platform:** take the two ways of writing a domain as one address ([#178](https://github.com/MathiasHilgert/frappe-api/issues/178)) ([65698e0](https://github.com/MathiasHilgert/frappe-api/commit/65698e0229b3adf4e082b9b5a641ccafb7596447))

## [0.9.1](https://github.com/MathiasHilgert/frappe-api/compare/v0.9.0...v0.9.1) (2026-12-31)


### Fixes

* **persistence:** end every wait in time, and free the name of all ended branches ([#169](https://github.com/MathiasHilgert/frappe-api/issues/169)) ([d966381](https://github.com/MathiasHilgert/frappe-api/commit/d966381f03ac8ef561e91e2487d87f299f61247c))

## [0.9.0](https://github.com/MathiasHilgert/frappe-api/compare/v0.8.0...v0.9.0) (2026-12-31)


### ⚠ BREAKING CHANGES

* **identity:** refuse two documents written as one, and settle what a review of the branches found ([#167](https://github.com/MathiasHilgert/frappe-api/issues/167))
* **http:** ask for the session first, name what a body lacks, and tie up loose ends of the platform ([#165](https://github.com/MathiasHilgert/frappe-api/issues/165))
* **branches:** load the hours of a branch, and say whether it is open ([#154](https://github.com/MathiasHilgert/frappe-api/issues/154))
* **http:** refuse a field that a request does not have ([#146](https://github.com/MathiasHilgert/frappe-api/issues/146))

### Features

* **branches:** ask what a branch does on each holiday, and tell what it needs ([#160](https://github.com/MathiasHilgert/frappe-api/issues/160)) ([89b0792](https://github.com/MathiasHilgert/frappe-api/commit/89b07929c14b0aa043607248c1cb788f66dd8ca2))
* **branches:** copy a branch, describe it, and mail its owners ([#158](https://github.com/MathiasHilgert/frappe-api/issues/158)) ([95cb3e2](https://github.com/MathiasHilgert/frappe-api/commit/95cb3e2a8bb98610c386736a6c3b70585588ed00))
* **branches:** create, list, read, edit and delete a branch ([#152](https://github.com/MathiasHilgert/frappe-api/issues/152)) ([b6191b3](https://github.com/MathiasHilgert/frappe-api/commit/b6191b3ac994d1757092ea25a6e060b51e5d6a56))
* **branches:** follow what owners do last, and keep what each branch is given ([#162](https://github.com/MathiasHilgert/frappe-api/issues/162)) ([fc64725](https://github.com/MathiasHilgert/frappe-api/commit/fc64725f472f9fbc11d313b100f29db6d8c8b559))
* **branches:** go on after a pause, correct the point, and ask at once for near holidays ([#163](https://github.com/MathiasHilgert/frappe-api/issues/163)) ([4b2aa36](https://github.com/MathiasHilgert/frappe-api/commit/4b2aa36e8b682514b3c4ce57e0970338db09e8bf))
* **branches:** let other modules, support and alerts see the branches ([#161](https://github.com/MathiasHilgert/frappe-api/issues/161)) ([69e14f1](https://github.com/MathiasHilgert/frappe-api/commit/69e14f1cd3079bf1fac7fda7754541935a0d5247))
* **branches:** load special dates, and pause or open a branch for a while ([#156](https://github.com/MathiasHilgert/frappe-api/issues/156)) ([60fab99](https://github.com/MathiasHilgert/frappe-api/commit/60fab994486599c29f830daf63bc62a3a520243f))
* **branches:** load the hours of a branch, and say whether it is open ([#154](https://github.com/MathiasHilgert/frappe-api/issues/154)) ([bf1018f](https://github.com/MathiasHilgert/frappe-api/commit/bf1018f2ab8fda2e1bfbd457168d882e78521c9e))
* **branches:** plan periods, next hours and several branches at once ([#157](https://github.com/MathiasHilgert/frappe-api/issues/157)) ([d747c82](https://github.com/MathiasHilgert/frappe-api/commit/d747c8209deaa5cdd335b2f4c1b3ed8b33ce204b))
* **branches:** put a branch in service, close it for good and open it again ([#155](https://github.com/MathiasHilgert/frappe-api/issues/155)) ([fc465e9](https://github.com/MathiasHilgert/frappe-api/commit/fc465e95772ec6ffc987624ce38bb445ab0c3b62))
* **branches:** say where a branch is, move it, and how the public reaches it ([#153](https://github.com/MathiasHilgert/frappe-api/issues/153)) ([5a69b35](https://github.com/MathiasHilgert/frappe-api/commit/5a69b35213f6d8f39bbe719027c7aa2bbf1ff37c))
* **branches:** say whether a branch is open, from its hours and an instant ([#150](https://github.com/MathiasHilgert/frappe-api/issues/150)) ([7b8df5f](https://github.com/MathiasHilgert/frappe-api/commit/7b8df5f245623a2f3f4b97c636e32b17b7ed8d02))
* **branches:** take a food truck to its stops, and turn a branch into one ([#159](https://github.com/MathiasHilgert/frappe-api/issues/159)) ([9897109](https://github.com/MathiasHilgert/frappe-api/commit/98971091a037cb96bb268f3a2918ce52d9e4b91e))
* **businesses:** tell other modules what a business says of itself ([#151](https://github.com/MathiasHilgert/frappe-api/issues/151)) ([2297285](https://github.com/MathiasHilgert/frappe-api/commit/22972855803ef1ce46a6714aa338691ae6de8d98))
* **http:** say every error in the language of whoever reads it ([#164](https://github.com/MathiasHilgert/frappe-api/issues/164)) ([67619fc](https://github.com/MathiasHilgert/frappe-api/commit/67619fc6548fc9096410ed0f6f25e88435478a4b))


### Fixes

* **branches:** free the name of a branch that ended, and mind the edges that two reviews found ([#168](https://github.com/MathiasHilgert/frappe-api/issues/168)) ([d50c469](https://github.com/MathiasHilgert/frappe-api/commit/d50c469a7c8ba988ae7b75ba5a488de9b0ee7b1f))
* **http:** ask for the session first, name what a body lacks, and tie up loose ends of the platform ([#165](https://github.com/MathiasHilgert/frappe-api/issues/165)) ([8d0c418](https://github.com/MathiasHilgert/frappe-api/commit/8d0c418491c425ae8a0a7acb376da4852d1834d6))
* **http:** refuse a field that a request does not have ([#146](https://github.com/MathiasHilgert/frappe-api/issues/146)) ([a674353](https://github.com/MathiasHilgert/frappe-api/commit/a674353f5b85991d1506eafd92f261d7fbf91e95))
* **identity:** refuse two documents written as one, and settle what a review of the branches found ([#167](https://github.com/MathiasHilgert/frappe-api/issues/167)) ([ec926a6](https://github.com/MathiasHilgert/frappe-api/commit/ec926a61be55e39cfcfcf613b75c9577bd89b907))

## [0.8.0](https://github.com/MathiasHilgert/frappe-api/compare/v0.7.0...v0.8.0) (2026-12-28)


### ⚠ BREAKING CHANGES

* **media:** one door for the pictures of a business ([#130](https://github.com/MathiasHilgert/frappe-api/issues/130))
* **http:** refuse a change that does not say which version it saw ([#120](https://github.com/MathiasHilgert/frappe-api/issues/120))

### Features

* **businesses:** bring other owners in by invitation ([#126](https://github.com/MathiasHilgert/frappe-api/issues/126)) ([f341058](https://github.com/MathiasHilgert/frappe-api/commit/f34105829810dee8d26db2f5c5dbff6e0d876461))
* **businesses:** close a business, and open it again within thirty days ([#128](https://github.com/MathiasHilgert/frappe-api/issues/128)) ([733ab16](https://github.com/MathiasHilgert/frappe-api/commit/733ab166448c51cf4703ef7d494f14dc70888d41))
* **businesses:** create a business and enter it ([#123](https://github.com/MathiasHilgert/frappe-api/issues/123)) ([b44e7c7](https://github.com/MathiasHilgert/frappe-api/commit/b44e7c7b60b3615420f3884a957e75b7c388310e))
* **businesses:** edit the profile, and read it in every language ([#124](https://github.com/MathiasHilgert/frappe-api/issues/124)) ([6aa3d58](https://github.com/MathiasHilgert/frappe-api/commit/6aa3d584a5d6a697de59ce3d544df2c795c855ec))
* **businesses:** hand a business to another of its owners ([#127](https://github.com/MathiasHilgert/frappe-api/issues/127)) ([3a115ce](https://github.com/MathiasHilgert/frappe-api/commit/3a115cebc1b977afdeadba7934d79af35e345f4e))
* **businesses:** the logo, in the profile, the lists and the mails ([#131](https://github.com/MathiasHilgert/frappe-api/issues/131)) ([a760a53](https://github.com/MathiasHilgert/frappe-api/commit/a760a5380145990f0446207f47a9214760fcbafc))
* **businesses:** three alerts on the businesses ([#133](https://github.com/MathiasHilgert/frappe-api/issues/133)) ([92d54fc](https://github.com/MathiasHilgert/frappe-api/commit/92d54fc689d52dc73f437dedf1af3c85c862b645))
* **businesses:** what support does when an owner cannot ([#129](https://github.com/MathiasHilgert/frappe-api/issues/129)) ([e8914b6](https://github.com/MathiasHilgert/frappe-api/commit/e8914b6422e99bb8fba1fac003ef01a762286542))
* **businesses:** whoever offers a business is told by mail ([#135](https://github.com/MathiasHilgert/frappe-api/issues/135)) ([f809e77](https://github.com/MathiasHilgert/frappe-api/commit/f809e770847fb5331a2b8fb92f73984ad32df92c))
* **http:** refuse a change that does not say which version it saw ([#120](https://github.com/MathiasHilgert/frappe-api/issues/120)) ([098a13b](https://github.com/MathiasHilgert/frappe-api/commit/098a13b9ed1d586710d5730bebece032b022ba98))
* **identity:** register with a link, and tell other modules who people are ([#125](https://github.com/MathiasHilgert/frappe-api/issues/125)) ([22e78dd](https://github.com/MathiasHilgert/frappe-api/commit/22e78dd97abe1c8e310f482525ea4eb7a471a1da))
* **media:** one door for the pictures of a business ([#130](https://github.com/MathiasHilgert/frappe-api/issues/130)) ([126eac9](https://github.com/MathiasHilgert/frappe-api/commit/126eac94d680f46e4509d6ccc8ef1c219daaf71d))
* **platform:** work in a tenant the server finds, and read once who belongs to it ([#119](https://github.com/MathiasHilgert/frappe-api/issues/119)) ([91e472f](https://github.com/MathiasHilgert/frappe-api/commit/91e472ff85328bf305ea46e2c25e39dc2322fb51))


### Fixes

* **businesses:** a business is born in the language it is read in ([#142](https://github.com/MathiasHilgert/frappe-api/issues/142)) ([7acbc9b](https://github.com/MathiasHilgert/frappe-api/commit/7acbc9b440f01df962290d5710770778f127659f))
* **businesses:** each offer of a business has its own mails ([#139](https://github.com/MathiasHilgert/frappe-api/issues/139)) ([e0f5069](https://github.com/MathiasHilgert/frappe-api/commit/e0f5069fa0e76568bc51d960032ce57fae700ee7))
* **businesses:** support gets no address of a logo nobody sees ([#140](https://github.com/MathiasHilgert/frappe-api/issues/140)) ([c358b47](https://github.com/MathiasHilgert/frappe-api/commit/c358b478a5ef91a4843e608d0df64439784c790c))
* **businesses:** undo a takeover also when the business was passed on ([#145](https://github.com/MathiasHilgert/frappe-api/issues/145)) ([13b4330](https://github.com/MathiasHilgert/frappe-api/commit/13b43306fa79849f63ff88b7cd81c92d6f6cd838))
* **businesses:** who had the business decides what a takeover undoes ([#137](https://github.com/MathiasHilgert/frappe-api/issues/137)) ([172fb1c](https://github.com/MathiasHilgert/frappe-api/commit/172fb1cf44376b49a43aabbbd98053c3eebc2203))
* **businesses:** whoever edits a text sees every language it takes ([#141](https://github.com/MathiasHilgert/frappe-api/issues/141)) ([350e2fc](https://github.com/MathiasHilgert/frappe-api/commit/350e2fc7e071ae51ffd23d6a332e09d202257cf4))
* **media:** a picture is ready only when it can be seen ([#138](https://github.com/MathiasHilgert/frappe-api/issues/138)) ([32c6130](https://github.com/MathiasHilgert/frappe-api/commit/32c6130759744d1b84f5328185d90f5853c783b0))

## [0.7.0](https://github.com/MathiasHilgert/frappe-api/compare/v0.6.0...v0.7.0) (2026-12-27)


### Features

* **persistence:** encrypt the keys of Data Protection ([#116](https://github.com/MathiasHilgert/frappe-api/issues/116)) ([6086abe](https://github.com/MathiasHilgert/frappe-api/commit/6086abef3bfbb0d35bcb5d071f1a927ac329d161))


### Fixes

* **dependencies:** end every check before the probe of a container gives up ([#114](https://github.com/MathiasHilgert/frappe-api/issues/114)) ([f863dae](https://github.com/MathiasHilgert/frappe-api/commit/f863daea2ccf30f412f2549a52c89ea15e78f2a5))
* **geo:** fail when an address call cannot be counted, not as a cap reached ([#105](https://github.com/MathiasHilgert/frappe-api/issues/105)) ([c49f2cf](https://github.com/MathiasHilgert/frappe-api/commit/c49f2cf88922a9be14e95f41ce85f2a4f92da43b))
* **http:** limit calls by what they cost, so registrations lock nobody out ([#112](https://github.com/MathiasHilgert/frappe-api/issues/112)) ([cd725be](https://github.com/MathiasHilgert/frappe-api/commit/cd725be6566f3c6f0f429c61e8d5cf8498d6aa5e))
* **identity:** measure as a wrong password or code only one that was wrong ([#106](https://github.com/MathiasHilgert/frappe-api/issues/106)) ([5c6f2a7](https://github.com/MathiasHilgert/frappe-api/commit/5c6f2a7655d791e98b74c5dc2e6fd96868842087))
* **identity:** refuse a language the platform does not have ([#113](https://github.com/MathiasHilgert/frappe-api/issues/113)) ([5a177b5](https://github.com/MathiasHilgert/frappe-api/commit/5a177b5d65b545b24498faa13294b4a7fa3f30ab))
* **messaging-nats:** stop the Worker without an error when a measure fails ([#111](https://github.com/MathiasHilgert/frappe-api/issues/111)) ([81dfea8](https://github.com/MathiasHilgert/frappe-api/commit/81dfea85d2ba39244a58c3b231e8b11924e30c31))
* **messaging:** publish the outbox with no transaction open ([#104](https://github.com/MathiasHilgert/frappe-api/issues/104)) ([ea48869](https://github.com/MathiasHilgert/frappe-api/commit/ea488694e2ded2aa0f94e986e37806384f5a7942))
* **persistence:** stop the hosts in time when PostgreSQL is frozen ([#115](https://github.com/MathiasHilgert/frappe-api/issues/115)) ([f82ac5f](https://github.com/MathiasHilgert/frappe-api/commit/f82ac5ff54470c6c4001b2a49fac31f5a9916b11))
* **triggers:** tell the audit of a refusal although the caller left meanwhile ([#101](https://github.com/MathiasHilgert/frappe-api/issues/101)) ([f9e39bc](https://github.com/MathiasHilgert/frappe-api/commit/f9e39bcc1ca090cecb12c81d39f58ede74311a39))


### Performance

* **messaging:** insert the messages of a unit of work in one statement ([#109](https://github.com/MathiasHilgert/frappe-api/issues/109)) ([ce6bda1](https://github.com/MathiasHilgert/frappe-api/commit/ce6bda11868b3cb17e765376682b7d64a0fd5210))
* **persistence:** make a save cost in proportion to what it saves ([#108](https://github.com/MathiasHilgert/frappe-api/issues/108)) ([21cfa90](https://github.com/MathiasHilgert/frappe-api/commit/21cfa908b262f1365d4695d468a9a9c633a3452a))

## [0.6.0](https://github.com/MathiasHilgert/frappe-api/compare/v0.5.0...v0.6.0) (2026-12-26)


### Features

* **caching:** remember for every tenant what a content gives ([#91](https://github.com/MathiasHilgert/frappe-api/issues/91)) ([9f50582](https://github.com/MathiasHilgert/frappe-api/commit/9f50582c8fbb1c0002e969b32bda7b818c1e6f76))
* **domain:** keep a text with its translations and who wrote each one ([#89](https://github.com/MathiasHilgert/frappe-api/issues/89)) ([a0a8eb9](https://github.com/MathiasHilgert/frappe-api/commit/a0a8eb96cda1a50acb300edaca4dc106d149a9e6))
* **messaging-nats:** forget old messages, and never one that waits ([#97](https://github.com/MathiasHilgert/frappe-api/issues/97)) ([52f2d7b](https://github.com/MathiasHilgert/frappe-api/commit/52f2d7b3812f29b12ab75e1693a0a4d157ba3edf))
* **platform:** read what a business writes in more languages than the system ([#90](https://github.com/MathiasHilgert/frappe-api/issues/90)) ([c15f578](https://github.com/MathiasHilgert/frappe-api/commit/c15f5784b410cd072d4ee3935cd2316c43e7b3aa))
* **translations:** translate the texts of any module on the spot ([#92](https://github.com/MathiasHilgert/frappe-api/issues/92)) ([a52288c](https://github.com/MathiasHilgert/frappe-api/commit/a52288ca9d1dbe592c2022bd2efa36a1aa8c8ba5))
* **translations:** translate what can wait, and insist for a day ([#93](https://github.com/MathiasHilgert/frappe-api/issues/93)) ([b5bff09](https://github.com/MathiasHilgert/frappe-api/commit/b5bff0989538d8737d82475993a899e96ef18eb2))


### Fixes

* **messaging-nats:** tell when a consumer falls behind or a message is refused ([#99](https://github.com/MathiasHilgert/frappe-api/issues/99)) ([00594d0](https://github.com/MathiasHilgert/frappe-api/commit/00594d08cab7dbb0e25718c92f7b1640acf2b38b))
* **persistence:** send again a scheduled message that nobody handled ([#96](https://github.com/MathiasHilgert/frappe-api/issues/96)) ([1a720dd](https://github.com/MathiasHilgert/frappe-api/commit/1a720ddb0dc416157b608f111d3689339258ea5a))

## [0.5.0](https://github.com/MathiasHilgert/frappe-api/compare/v0.4.0...v0.5.0) (2026-12-24)


### Features

* **audit:** end what the audit has kept for long enough, and tell when it is not well ([#85](https://github.com/MathiasHilgert/frappe-api/issues/85)) ([c5ea4ab](https://github.com/MathiasHilgert/frappe-api/commit/c5ea4ab0791bc42e99282ca8498c6ed5e3d07ea4))
* **audit:** let whoever may read the audit of a tenant, and only what they may see ([#83](https://github.com/MathiasHilgert/frappe-api/issues/83)) ([622a87b](https://github.com/MathiasHilgert/frappe-api/commit/622a87b7d0004f1fcb189c4c50ddac2bd81c67b9))
* **audit:** let whoever runs the platform read the audit and erase somebody from it ([#84](https://github.com/MathiasHilgert/frappe-api/issues/84)) ([1013c25](https://github.com/MathiasHilgert/frappe-api/commit/1013c25ede6f308d55dd661ab5a8dd3bf2f9e50f))
* **audit:** seal the audit each hour, and tell when it is not what was sealed ([#86](https://github.com/MathiasHilgert/frappe-api/issues/86)) ([18d432f](https://github.com/MathiasHilgert/frappe-api/commit/18d432f4fa4c6f349b20ac97bea559e466c29e8c))
* **persistence:** keep an audit nobody can change, and settle what it may hold ([#80](https://github.com/MathiasHilgert/frappe-api/issues/80)) ([1dbcc2a](https://github.com/MathiasHilgert/frappe-api/commit/1dbcc2a676b7b2d16d10001f4b9a47b207c8efa8))
* **persistence:** record every change with who made it, in its own transaction ([#81](https://github.com/MathiasHilgert/frappe-api/issues/81)) ([93bd7d6](https://github.com/MathiasHilgert/frappe-api/commit/93bd7d645dad7a108c55d053598350f2b133c724))
* **platform:** audit who comes in, who is refused and who looks, and from where ([#82](https://github.com/MathiasHilgert/frappe-api/issues/82)) ([67bff5e](https://github.com/MathiasHilgert/frappe-api/commit/67bff5efb09900775b57aada77208eeb81893e90))
* **platform:** know who acts and who started it, through every message ([#79](https://github.com/MathiasHilgert/frappe-api/issues/79)) ([27ebf54](https://github.com/MathiasHilgert/frappe-api/commit/27ebf54e56abdd70030d5b2709bed5151e6cc94b))

## [0.4.0](https://github.com/MathiasHilgert/frappe-api/compare/v0.3.0...v0.4.0) (2026-12-22)


### Features

* **http:** serve what is the caller's own, and ask again who is there before a delicate change ([#68](https://github.com/MathiasHilgert/frappe-api/issues/68)) ([a2f3c57](https://github.com/MathiasHilgert/frappe-api/commit/a2f3c572ecf36a822a83380c3c2c7cc342c7c881))
* **identity:** change the email and the profile, and give an account back to its owner ([#74](https://github.com/MathiasHilgert/frappe-api/issues/74)) ([123604f](https://github.com/MathiasHilgert/frappe-api/commit/123604f6ddd3e5cc0dd9c665cb460ff94b818517))
* **identity:** publish the terms and the privacy policy people accept ([#70](https://github.com/MathiasHilgert/frappe-api/issues/70)) ([0760c63](https://github.com/MathiasHilgert/frappe-api/commit/0760c63235b09441ce1df9f5f4cf7dfc2dfbffff))
* **identity:** recover and change the password, and prove again who is there ([#73](https://github.com/MathiasHilgert/frappe-api/issues/73)) ([dfc8bef](https://github.com/MathiasHilgert/frappe-api/commit/dfc8befc33d4e663f89e6b709b967404d57d69b1))
* **identity:** register with an email and a password, and open a session with the code ([#71](https://github.com/MathiasHilgert/frappe-api/issues/71)) ([b657a87](https://github.com/MathiasHilgert/frappe-api/commit/b657a87bb922726763da8f8227f91c204ac8e53f))
* **identity:** sign in with a password, and list and close the sessions ([#72](https://github.com/MathiasHilgert/frappe-api/issues/72)) ([41783ae](https://github.com/MathiasHilgert/frappe-api/commit/41783ae84ce316bdb515ce45e199e68d8bb460d0))
* **identity:** stop the codes of an address after twenty wrong ones in a row ([#77](https://github.com/MathiasHilgert/frappe-api/issues/77)) ([62d5911](https://github.com/MathiasHilgert/frappe-api/commit/62d591124d068b0a02f9e27511428e8206f95bf5))
* **identity:** tell other modules what happens to an account, and measure and watch it ([#75](https://github.com/MathiasHilgert/frappe-api/issues/75)) ([1193c3b](https://github.com/MathiasHilgert/frappe-api/commit/1193c3ba4dd5c7537f28f745856037a26a419135))
* **notifications:** send mails with a design, and keep the texts in files by language ([#69](https://github.com/MathiasHilgert/frappe-api/issues/69)) ([93e7dbd](https://github.com/MathiasHilgert/frappe-api/commit/93e7dbd77d1a352705511fb5c37da0d8a11f27a5))
* **persistence:** keep people who belong to no business in private tables ([#67](https://github.com/MathiasHilgert/frappe-api/issues/67)) ([d1eb6b4](https://github.com/MathiasHilgert/frappe-api/commit/d1eb6b4d1a681e0d34d6a28b62f786ccc3e4f7d3))


### Fixes

* **platform:** close what the identity work found around it ([#76](https://github.com/MathiasHilgert/frappe-api/issues/76)) ([797a2df](https://github.com/MathiasHilgert/frappe-api/commit/797a2dfdafac96cc36548a51229b427e9e5583d3))

## [0.3.0](https://github.com/MathiasHilgert/frappe-api/compare/v0.2.0...v0.3.0) (2026-12-21)


### ⚠ BREAKING CHANGES

* **geo:** publish one shape for each thing the API of places answers ([#64](https://github.com/MathiasHilgert/frappe-api/issues/64))

### Fixes

* **geo:** publish one shape for each thing the API of places answers ([#64](https://github.com/MathiasHilgert/frappe-api/issues/64)) ([f26cef3](https://github.com/MathiasHilgert/frappe-api/commit/f26cef32933aac6da5e79da3f05d8bd9acaadbf3))
* **geo:** publish the limits of what an address request carries ([#66](https://github.com/MathiasHilgert/frappe-api/issues/66)) ([e4d7b03](https://github.com/MathiasHilgert/frappe-api/commit/e4d7b03214c6c74ed5b1613e8a879bd58db95879))

## [0.2.0](https://github.com/MathiasHilgert/frappe-api/compare/v0.1.0...v0.2.0) (2026-12-21)


### Features

* **application-abstractions:** make numbered lists as complete as cursor lists ([#34](https://github.com/MathiasHilgert/frappe-api/issues/34)) ([25b1ec1](https://github.com/MathiasHilgert/frappe-api/commit/25b1ec11be17f965da013cc98761671fe4452575))
* **geo:** keep the holidays of provinces and capitals that their own law fixes ([#40](https://github.com/MathiasHilgert/frappe-api/issues/40)) ([e49716f](https://github.com/MathiasHilgert/frappe-api/commit/e49716f23a26297f27584841711c1600d024acaa))
* **geo:** keep the national holidays of each year from the official file and the law ([#39](https://github.com/MathiasHilgert/frappe-api/issues/39)) ([4ba956d](https://github.com/MathiasHilgert/frappe-api/commit/4ba956daf1816160baa44e1380d2e39c38a31f31))
* **geo:** serve the catalogue of countries, divisions, localities, currencies and languages ([#38](https://github.com/MathiasHilgert/frappe-api/issues/38)) ([f0920b2](https://github.com/MathiasHilgert/frappe-api/commit/f0920b28af0375e17ea1eccebca0816be9df215f))
* **geo:** suggest addresses and resolve the chosen one through a chain of providers ([#41](https://github.com/MathiasHilgert/frappe-api/issues/41)) ([f84f037](https://github.com/MathiasHilgert/frappe-api/commit/f84f037e220c9d60c3f25614a3121e8c7ed41f1e))
* **hosting-defaults:** count a caller once for every replica, by the address a proxy forwards ([#56](https://github.com/MathiasHilgert/frappe-api/issues/56)) ([d2767a1](https://github.com/MathiasHilgert/frappe-api/commit/d2767a180d09e5965193ad7a0b8865c3a9bc0f2e))
* **http:** serve routes and cache values that belong to no tenant ([#36](https://github.com/MathiasHilgert/frappe-api/issues/36)) ([3d0d6a4](https://github.com/MathiasHilgert/frappe-api/commit/3d0d6a49c3c8c8bb06d812e4565238376d4e1520))
* **messaging:** let a declared event travel with no tenant ([#37](https://github.com/MathiasHilgert/frappe-api/issues/37)) ([bea08e1](https://github.com/MathiasHilgert/frappe-api/commit/bea08e1152c43e625717ff967d1b319b33691cd0))
* **persistence:** hold data that belongs to no tenant ([#35](https://github.com/MathiasHilgert/frappe-api/issues/35)) ([eddee67](https://github.com/MathiasHilgert/frappe-api/commit/eddee67ad42e29247df1cadcdae1685f19347115))


### Fixes

* **geo:** retire the calendar of a place that leaves the holiday file, and do not delete it ([#63](https://github.com/MathiasHilgert/frappe-api/issues/63)) ([406dc56](https://github.com/MathiasHilgert/frappe-api/commit/406dc56e8e67b7bf6c729100f197ae5783a66619))
* **hosting-defaults:** count a caller by its user alone, and credentials nobody accepts ([#58](https://github.com/MathiasHilgert/frappe-api/issues/58)) ([05e3285](https://github.com/MathiasHilgert/frappe-api/commit/05e32856e3374aa65677c53388921416e609dcf8))
* **hosting-defaults:** let a web client read the headers it acts on ([#46](https://github.com/MathiasHilgert/frappe-api/issues/46)) ([a61def2](https://github.com/MathiasHilgert/frappe-api/commit/a61def23cad82f9f7f962ec9b694b1cfcc846a61))
* **http:** answer a whole problem whatever the client accepts, with nothing internal in it ([#59](https://github.com/MathiasHilgert/frappe-api/issues/59)) ([8d422a5](https://github.com/MathiasHilgert/frappe-api/commit/8d422a58e0dd88b0f8c85fcfd83439b9315e4efe))
* **http:** answer an unreadable body in one shape, with a detail on every problem ([#53](https://github.com/MathiasHilgert/frappe-api/issues/53)) ([a6ce8e3](https://github.com/MathiasHilgert/frappe-api/commit/a6ce8e3eac6c9156fcfbf7874087fc7f65d070f2))
* **http:** give every problem a title, in the language of the request ([#62](https://github.com/MathiasHilgert/frappe-api/issues/62)) ([d6ec2bb](https://github.com/MathiasHilgert/frappe-api/commit/d6ec2bbd5185a454a9b1dc7319673211b705d605))
* **persistence:** keep a global row from naming who wrote it, and tenant work from caching for all ([#55](https://github.com/MathiasHilgert/frappe-api/issues/55)) ([dddcba7](https://github.com/MathiasHilgert/frappe-api/commit/dddcba7832f851eb7e733eee5f8cb6a1ca6b3d99))
* **persistence:** publish the events of an aggregate deleted in the unit of work that raised them ([#52](https://github.com/MathiasHilgert/frappe-api/issues/52)) ([6143dc7](https://github.com/MathiasHilgert/frappe-api/commit/6143dc70f7f076a387bd42a212c3a7f2412713e5))
* **persistence:** refuse to delete an aggregate that is not at the version the caller named ([#57](https://github.com/MathiasHilgert/frappe-api/issues/57)) ([80dc433](https://github.com/MathiasHilgert/frappe-api/commit/80dc433890f057172cf2c15cff072311ae130183))

## 0.1.0 (2026-12-17)


### Features

* **analyzers:** fail the build when code breaks the architecture ([#21](https://github.com/MathiasHilgert/frappe-api/issues/21)) ([af6689f](https://github.com/MathiasHilgert/frappe-api/commit/af6689f635f5148a93fca039736c2b9617f5e08d))
* **application-abstractions:** declare what a use case needs as ports ([#6](https://github.com/MathiasHilgert/frappe-api/issues/6)) ([39cc943](https://github.com/MathiasHilgert/frappe-api/commit/39cc943c5bfcfa9e0f1aab71c955e9116ced67bf))
* **blobs:** upload files straight to object storage ([#16](https://github.com/MathiasHilgert/frappe-api/issues/16)) ([486a712](https://github.com/MathiasHilgert/frappe-api/commit/486a712419689d2e17922d09839edccafbc8b254))
* **caching:** cache reads without leaking across tenants ([#14](https://github.com/MathiasHilgert/frappe-api/issues/14)) ([43e6b5f](https://github.com/MathiasHilgert/frappe-api/commit/43e6b5ffd9f72d7c9b597aeb906ab5c9fc9d556d))
* **cli:** generate a working module in one command ([#27](https://github.com/MathiasHilgert/frappe-api/issues/27)) ([091a242](https://github.com/MathiasHilgert/frappe-api/commit/091a2427ff20910ee1f793b265f076e98db852b2))
* **dependencies:** keep serving when an optional dependency is down ([#9](https://github.com/MathiasHilgert/frappe-api/issues/9)) ([c6e3842](https://github.com/MathiasHilgert/frappe-api/commit/c6e384278acd45caec7216bcf46526ea8115ab43))
* **domain:** make invalid domain objects impossible to build ([#4](https://github.com/MathiasHilgert/frappe-api/issues/4)) ([c771885](https://github.com/MathiasHilgert/frappe-api/commit/c7718851cfc923da54fccff46a30de96468607b1))
* **feature-flags:** switch features per tenant ([#15](https://github.com/MathiasHilgert/frappe-api/issues/15)) ([27ef762](https://github.com/MathiasHilgert/frappe-api/commit/27ef76210d897f80050afc969c92caa6b4f2ea98))
* **hosting-defaults:** secure and observe every request by default ([#20](https://github.com/MathiasHilgert/frappe-api/issues/20)) ([1bc7791](https://github.com/MathiasHilgert/frappe-api/commit/1bc7791b5c4d287343c3a90931b10e970c39a292))
* **http:** answer every error the same way ([#18](https://github.com/MathiasHilgert/frappe-api/issues/18)) ([43fbffb](https://github.com/MathiasHilgert/frappe-api/commit/43fbffb01381a5309673a0652233da6dec065dc0))
* **messaging-nats:** deliver messages at least once, apply them once ([#12](https://github.com/MathiasHilgert/frappe-api/issues/12)) ([6326bb9](https://github.com/MathiasHilgert/frappe-api/commit/6326bb9803a741a78d63d6c5cee597aab2aa4fe4))
* **messaging:** name every message contract by hand ([#10](https://github.com/MathiasHilgert/frappe-api/issues/10)) ([dac512c](https://github.com/MathiasHilgert/frappe-api/commit/dac512cde42f8a43283ae36c621edcb673ded7e1))
* **modules:** plug in modules without hosts knowing their insides ([#8](https://github.com/MathiasHilgert/frappe-api/issues/8)) ([afd6120](https://github.com/MathiasHilgert/frappe-api/commit/afd6120c585dcb730c436081eb23c8f1c7ad49f6))
* **notifications:** email users in their own language ([#17](https://github.com/MathiasHilgert/frappe-api/issues/17)) ([a5b0775](https://github.com/MathiasHilgert/frappe-api/commit/a5b077555b8baa31d32dbf06d5c1d447bbea5918))
* **persistence:** isolate tenants and publish only what commits ([#19](https://github.com/MathiasHilgert/frappe-api/issues/19)) ([ff46024](https://github.com/MathiasHilgert/frappe-api/commit/ff46024a2ba23ab7227ad7d0cd895278dffcd08b))
* **primitives:** return expected failures as values, not exceptions ([#3](https://github.com/MathiasHilgert/frappe-api/issues/3)) ([868a65c](https://github.com/MathiasHilgert/frappe-api/commit/868a65c881acff3f52ac00bec837114f31abb918))
* **scheduling-quartz:** run each job once across replicas ([#13](https://github.com/MathiasHilgert/frappe-api/issues/13)) ([74ba35a](https://github.com/MathiasHilgert/frappe-api/commit/74ba35ab81b7db9860f3358ad267045f452b21d2))
* **scheduling:** declare jobs that run per tenant or once ([#11](https://github.com/MathiasHilgert/frappe-api/issues/11)) ([03c8613](https://github.com/MathiasHilgert/frappe-api/commit/03c86139bca51bccbffe74ecab622ef6b76ccb14))
* **triggers:** run every use case in one guarded transaction ([#7](https://github.com/MathiasHilgert/frappe-api/issues/7)) ([b68e4cb](https://github.com/MathiasHilgert/frappe-api/commit/b68e4cb99404e328118164fe338249596f7a11c3))
* **widgets:** add a module that shows how every piece is used ([#24](https://github.com/MathiasHilgert/frappe-api/issues/24)) ([067798a](https://github.com/MathiasHilgert/frappe-api/commit/067798a07c1b6ef6b09a91a14fe66502d3d6fcae))

## 0.0.0

Nothing is released yet.
