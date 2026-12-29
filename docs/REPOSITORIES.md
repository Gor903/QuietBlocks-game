# The two repositories

Split on 29 Dec 2026, in the same way as Echolocation.

| Repository | Visible to | Holds |
| --- | --- | --- |
| `Gor903/QuietBlocks-game` (this one) | everyone | the code, tests, docs, signed builds |
| `Gor903/QuietBlocks` | everyone | the privacy page, store pictures, and this repository as the `game` submodule |

The game, App Store Connect and Play Console use
`https://gor903.github.io/QuietBlocks/privacy/`. Never rename
`Gor903/QuietBlocks`, make it private or turn its Pages off.

**Edit the privacy page here**, in `docs/publishing/privacy/`. The `publish`
workflow copies it to `Gor903/QuietBlocks` and moves the `game` submodule.
That needs a deploy key which can write to `Gor903/QuietBlocks`, stored here
as the secret `PUBLIC_DEPLOY_KEY`. Without the secret the workflow does
nothing, and the files have to be copied and pushed by hand.
