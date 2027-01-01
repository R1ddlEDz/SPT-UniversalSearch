# Changelog

## 0.2.0 Alpha (development, untested)
- Prototype automatic retrieval of English and Chinese locale maps through SPT's existing request handler; local locale fallback retained.
- Read-only requests to the two locale routes, no separate IP or credentials.
- Publish a ready-to-extract ZIP with Build-Release.ps1 after local tests and compilation.
- Installer no longer requires local locale files; remote client testing pending.

## 0.1.2 Alpha
- Embedded OpenCC 1.1.9 conversion data; no Windows NLS dependency.
- Simplified Chinese, Traditional Chinese and English search aliases.
- Source build and local SPT locale discovery.
- Initial user-tested version for SPT 5.0.1. Game screens and Fika compatibility still need broader testing.
