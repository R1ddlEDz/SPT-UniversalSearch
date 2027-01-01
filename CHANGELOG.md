## 0.3.2 Alpha — user-tested

- Correct native stash collection from HashSet to List; Add returns void, use Contains.
- Read recipe scope for conservative hideout query mapping; fall back if scope unavailable.
- Add diagnostics per query type and scoped translation tests.
- No changes to original MatchScore or short-query patches.
- User confirmed successful in-game stash and hideout multilingual searches; logs confirmed list extension and recipe-scope adapters.
- Wider Fika and mod compatibility pending.

## 0.3.1 Alpha — experimental test build

- Retain browse/handbook scoring unchanged, including GPU substring matches.
- Add stash template ID set extension and conservative hideout search parameter mapping.
- Remove magazine-preset diagnostic probe from the test scope.
- Add independent-query tests; build and in-game verification pending.

## 0.3.0 Alpha — experimental test build

- Retain 0.2.2 browse short-query adaptation and multilingual index.
- Add opt-out plain two-Han fallback for indexed candidates reaching the native scorer, without changing additional UI thresholds.
- Add bounded, observation-only UI probes for browse, handbook, stash, hideout production and magazine presets.
- Add correlation unit tests and a manual test checklist. Not yet compiled or run in the game in this environment.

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
