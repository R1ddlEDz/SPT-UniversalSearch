# Changelog

## 0.2.2 Alpha (user-tested)
- Two-character Chinese item search confirmed working by the user on SPT 5.0.1.
- Correct the two-character adaptation at the observed browse Filter call.
- Only two Han characters get internally forwarded and decoded at SearchQuery.Create.
- Preserve native scorer ranking; guarded literal substring fallback for short queries.
- No global threshold mutation; normal English and longer queries unchanged.
- 0.2.1 user log confirmed connected server locale index ready (6620 IDs).

## 0.2.1 Alpha (superseded; two-character test failed)
- Prototype two-character browse search by changing the exposed native threshold from 3 to 2.
- Config switch and lightweight callback/filter diagnostics.
- Existing 0.2.0 alias search and connected-server retrieval unchanged.

## 0.2.0 Alpha (user-tested, partial)
- Three-character-and-longer search confirmed working by the user.
- Prototype automatic retrieval of English and Chinese locale maps through SPT's existing request handler; local locale fallback retained.
- Read-only requests to the two locale routes, no separate IP or credentials.
- Publish a ready-to-extract ZIP with Build-Release.ps1 after local tests and compilation.
- Installer no longer requires local locale files; remote client testing pending.

## 0.1.2 Alpha
- Embedded OpenCC 1.1.9 conversion data; no Windows NLS dependency.
- Simplified Chinese, Traditional Chinese and English search aliases.
- Source build and local SPT locale discovery.
- Initial user-tested version for SPT 5.0.1. Game screens and Fika compatibility still need broader testing.
