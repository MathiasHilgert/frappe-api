# Changelog

One version for the whole monolith. release-please writes this file from the titles of the merged pull requests.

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
