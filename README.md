# Innovayse Sites: hostpanel plugin

Repository: github.com/innovayse/hostpanel-sites. Published by Innovayse; see [LICENSE](LICENSE).

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Writing and publishing plugins](https://hostpanel.innovayse.com/docs/developers/write-a-plugin) |
[Discord](https://discord.gg/NfqTkyTgD)

Licence: see [LICENSE](LICENSE). The plugin is free: it is listed on the plugin marketplace as a Free plugin under the official publisher, with no licence key. Generating and editing sites uses the Innovayse AI service, which is billed separately by its own plan.

A free, signed hostpanel plugin (`innovayse-sites`, manifest v2, type `Fulfilment`) that sells and runs the AI
site builder inside a hostpanel client panel: AI credits granted when an invoice is paid, one site per live hosting
service (stage + prod hosting accounts), a streamed chat with the AI, a stage preview and a Publish button. hostpanel
stays generic; everything specific to Innovayse lives here.

## What it does

| Host event / route | What the plugin does |
|---|---|
| Invoice paid (`OnInvoicePaid`) | Grants `metadata.credits × quantity` of the AI credits lines to the client's owner under `{prefix}-inv-{invoiceId}`, then resumes the owner. Earlier unspent credits expire (no roll-over). |
| Refund advice | Caps a refund at the other product lines plus the credits lines' amount × unused share. |
| Invoice refunded | Takes back `floor(granted × min(1, refunded / credits lines' amount))` credits, as a cumulative target. |
| Renewal lapsed | Pauses the owner's AI until a newer payment resumes it. |
| `POST /services/{serviceId}/site` | Binds the live hosting service and a free stage hosting service to a new site; the host issues an SSH deploy key on each account and the plugin hands it straight to innovayse-sites. |
| `GET /services/{serviceId}/site`, `…/site/versions` (`?page=`), `…/site/credits` | The site (no host, user, key, site id or owner), its versions, the client's credits. |
| `GET /services/{serviceId}/site/state` | What the builder page's top line reads: site name and domain, live and credits badges, the add-credits link, the Publish button's visibility, label and `publishVersion`, the publish state and the sentence over each preview source. Every value is read from the services; none is remembered. |
| `POST /services/{serviceId}/site/undo` | Puts the previous version back on the stage preview; the live site is not touched (`strict` rate limit, `PlaceNewOrders`). |
| `POST /services/{serviceId}/site/selection` | Looks the elements a browser claims are selected on the preview up against the version held there and answers their labels; a stale release or an unknown id goes no further (`strict` rate limit, `ViewProductsServices`). The chat send repeats the same check before the AI hears of the turn. |
| `POST /services/{serviceId}/site/publish` | Publishes the version live on stage to prod (client button only; `strict` rate limit, `PlaceNewOrders`; the builder sends the `expectedVersion` it showed, from `publishVersion`). |
| `POST` / `GET /services/{serviceId}/site/chat`, `GET …/site/chat/status`, `POST …/site/chat/reset` | Streams an AI turn (a message of at most 8000 characters, optionally with a preview selection; `heavy` rate limit) into the host's chat block, which then reads the credits, the site and its versions again (chat `refresh`, innovayse/hostpanel#778); keeps the last 40 messages; after a turn whose stream was cut off (a reload), the history and the status read the conversation from innovayse-ai, show that it still runs and keep its answer once it has ended; starts a new conversation. |
| `GET /credits`; admin `GET /overview`, `GET /services/{serviceId}` | Dashboard card, admin overview (keys only as "configured"; its connection line is the status check in the admin's language), admin service panel. |
| Host status line (`IPluginStatus`) | The same connection check, in English, for the plugins page. |

The client area also gets a full-width builder page, `/services/{serviceId}/builder` (`ui.client.pages`, layout `workspace`, permission `ViewProductsServices`), drawn from `package/views/builder.json`: a header with the state badges and Publish, then a split of the chat and preview, versions and domain tabs.

Routes are declared in `plugin.json` under `api.client` and `api.admin` (the SDK endpoint contract), and the manifest
declares the `endpoints` capability, without which the host serves a Fulfilment plugin no routes and no UI. The host
matches a request by area, method and template and hands the declared template back in `PluginCall.Route`; the plugin
dispatches on that triple (`Application/Endpoints/RouteTemplates.cs`). A body is read only when sent as `application/json` and at most
64 KB. A problem answers a snake_case code (the sentence key: `site.notFound` is `site_not_found`) and the sentence in the
caller's language as its detail. Routes have no ids, so the views in `package/views` name a route by method and path
(`PluginViewRoute`: `{ "method": "post", "path": "/services/{serviceId}/site/publish" }`), written exactly as declared;
the area is that of the page or slot showing the view, and each `{serviceId}` is filled from the slot context key the
widget asks for (`contextKeys`).

**Host requirements.** A Hostpanel build that serves the `endpoints` capability, client plugin pages and slots and plugin
SSH access (innovayse/hostpanel#843 and later) and accepts manifest `sdkVersion` `1.0`. Element selection on the builder preview also needs a build that includes innovayse/hostpanel#946, the first one after v0.4.0 that refuses a resend whose page changed and has a frame send `ready` again after a release change.

The owner of a hostpanel client is `{ownerPrefix}:{first 40 hex of SHA-256(ClientRef)}`, where `ClientRef` is the host's
plugin-scoped reference to the client: the same in fulfilment contexts and endpoint calls.

## Brand assets

The plugin icon (`package/icon.svg`), the cover and the screenshots use the Innovayse AI mark from the Innovayse brand set, copied unchanged, in the brand colours. The cover and screenshot sources are in `design/` and the images in `package/screenshots/` are rendered from them at 1600 by 1000.

## Settings (admin → Apps & Integrations → Innovayse Sites)

| Key | Type | Meaning |
|---|---|---|
| `sitesApiBaseUrl` | url, required | innovayse-sites API (https, or http to a container name or a `.local`/`.test` host). |
| `sitesApiKey` | secret, required | An innovayse-sites Owner key with `sites:publish`. |
| `aiApiBaseUrl` | url, required | innovayse-ai API. |
| `aiServiceKey` | secret, required | innovayse-ai Sites service key (`AI_SITES_SERVICE_KEY`). |
| `ownerPrefix` | text, required | 1-16 lowercase letters or digits, e.g. `hp1`; never change it once credits were sold. |
| `prodProductIds`, `stageProductIds` | text, required | Comma-separated hostpanel product ids of the live and stage hosting products. |
| `creditsProductIds`, `creditsSku` | text | The AI credits product(s); SKU defaults to `isites.credits`. |
| `orderUrl` | url | The storefront page that sells the products; shown when something is missing. |
| `nameservers` | textarea | One per line, shown on the Domain tab. |
| `previewPort` | number | Optional, 1-65535: the port the stage/prod preview links carry. Only for a hosting stand-in that serves the sites on a non-default port; a stand-in that is not one of the customer's hosting services needs its origin in the package's `PREVIEW_ORIGINS` with the same port (`https://*.sites.example.com:8443`). Leave empty when sites answer on 443. |
| `upstreamTimeoutSeconds` | number | 1-120, default 20. Bounds every call to innovayse-sites and innovayse-ai, the start of a chat turn, and each silence inside a chat stream (a stream quiet for longer is ended). innovayse-ai sends a keepalive every 15 s (its `ChatOptions.KeepAliveSeconds` default), so keep this above that interval. |

**Product binding is the host's, not a plugin setting.** On hostpanel's Plugins page the operator binds the plugin's slot
widgets (the client service tab `site` and the admin service panel `site`) to the live hosting product(s), and the stage
product(s) as well, because the host issues SSH access (`IssueSshAccessAsync`) only for a service whose product is bound
that way. Bind them to both so the "Open live site" and "Open stage preview" links and the preview work: both the live
and the stage site are the customer's own hosting services, and Hostpanel opens links and previews on the reader's own
service domains, so the package declares no fixed origins. This needs a Hostpanel version that accepts service domains for
plugin links; an older one shows blank links. A widget never bound falls back to the manifest's `productIds`, which this manifest leaves empty (every
product). The plugin keeps one check of its own that the host binding cannot replace: `prodProductIds` and
`stageProductIds` decide which of the caller's services is the live one and which a stage, and a route refuses a service
that is neither. An older install's `bound_products` value is no longer read.

When the host refuses SSH access, creating a site answers one sentence per reason: not bound for AI sites (409, contact
support), service not found (404), service not active or without SSH (409), SSH key limit reached (409), hosting server
not answering (503, try again later).

## Products to create in hostpanel

- **AI Hosting**: shared hosting (live), SKU `isites.prod`.
- **AI Hosting stage**: shared hosting, SKU `isites.stage`, price 0 or a token amount.
- **AI credits monthly**: Digital, SKU `isites.credits`, metadata `{"credits": 1000}`, a grace period. Credits do not roll
  over: each renewal's grant expires what the previous month left. Top-ups are not sold in this version.

Both hosting products need a **package name** and a **server group** with the hosting server (CWP), or hostpanel cannot
create their accounts. hostpanel never invents a hosting username, so an accepted or paid order leaves both hosting
services **Pending** on purpose: the client finishes each one from the client area (dashboard alert "needs setup" →
**Complete setup**: domain, username, password), and that creates the account and makes the service Active. An admin can
do the same from the service page (fill domain and username, then **Create**). The site builder tab works once the live
service is Active and a stage service is Active too, so tell clients in the product description to complete the setup
of both services after paying.

hostpanel has no required-companion products yet, so the storefront group description asks the client to order all
three; the plugin explains what is missing when one is.

## Install from the signed package

1. Download `innovayse-sites-<version>.zip` (and its `.sha256`) from the repository's GitHub release.
2. Make Hostpanel trust the release key: the maintainers publish its key id and public key; an operator adds them as
   `PluginSigning__OperatorKeys__0__KeyId` and `PluginSigning__OperatorKeys__0__PublicKey` (base64 of the 32-byte public
   key) unless they already ship in Hostpanel's `PluginSigning:MaintainerKeys`. Outside Development and Testing an
   unsigned or unknown-key package is refused.
3. Admin -> Plugins -> upload the zip (or place it in the install folder); an upgrade is staged and applied on restart.
4. Admin -> Apps & Integrations -> Innovayse Sites: enter the settings above and enable it.
5. Admin -> Plugins: bind the slot widgets to the live and stage hosting products (see "Product binding").

## Build, test, sign and package

Naming is `Innovayse.Hostpanel.Plugins.<Name>`: the host reserves the `Innovayse.Hostpanel.` assembly prefix for its own assemblies and carves out exactly this plugin namespace, so an official plugin ships as `Innovayse.Hostpanel.Plugins.<Name>.dll`.
Projects: `src/Innovayse.Hostpanel.Plugins.Sites` and `tests/Innovayse.Hostpanel.Plugins.Sites.Tests`; the plugin id stays `innovayse-sites`.

The plugin references the hostpanel SDK as the NuGet package `Hostpanel.Sdk` (renamed from `Innovayse.SDK` in 3.0.0) from
nuget.org (`nuget.config` lists no other source apart from a commented local line for an unreleased build), pinned to one
exact version, `[3.2.0]`, in `Directory.Packages.props` (`ExcludeAssets="runtime"` in the plugin: the host loads its own
SDK). A plugin built on SDK 3.x does not load on a host that ships SDK 2.x. No project or path outside this repository is
referenced. Dependencies are updated by hand with the code that needs them; no bot opens pull requests here.

Code layout (details in [rules/plugin.md](rules/plugin.md)): `Domain` (owner references, site and credit shapes),
`Application` (`SitesPlugin`, the routes, the credit fulfilment, the settings and the `ISitesApi` / `IAiSitesApi` ports),
`Infrastructure` (the two HTTP clients and the settings reader). `LayerDependencyTests` pins that dependencies point
inward. The rules every change follows are in [rules/](rules/README.md) and [CONTRIBUTING.md](CONTRIBUTING.md).

```bash
scripts/test.sh                            # all tests, in a throwaway SDK container (no host dotnet needed)
sh scripts/tests/build-package-origins-test.sh
scripts/build-package.sh 1.0.0 /path/to/signing.key <key-id>   # PREVIEW_ORIGINS is optional
```

`build-package.sh` is the local flow. It publishes the plugin in a throwaway container and stages `out/innovayse-sites` with
`scripts/package.sh` (the plugin DLL only, no SDK copy, plus `package/` with its `icon.svg` and its `screenshots/` images, `LICENSE` and `CHANGELOG.md`; the editable source of the cover is `design/sites-cover.svg` and is not packaged), which fills in
the version and, when `PREVIEW_ORIGINS` is set, extra origins the links may open (optional:
each `https://host` or `https://*.domain` with an optional port; an http or malformed entry is refused). Leave it empty for a
package that works on every Hostpanel install: the manifest then keeps an empty `externalOrigins` list and the host opens the
links on the reader's own hosting service domains. The script signs it with
`scripts/sign-package.sh` and zips it to `dist/innovayse-sites-<version>.zip` with a `.sha256` beside it.

**Signing.** `sign-package.sh` writes the host's format v1 (hostpanel `PluginSignaturePayload`): Ed25519 over
`innovayse-plugin-signature-v1`, `key <keyId>` and one `<sha256> <path>` line per file, as `plugin.sig`
`{"keyId","signature"}`. The key file is an Ed25519 PEM (`openssl genpkey -algorithm ed25519`) or the base64 raw key
written by hostpanel's `backend/tools/Innovayse.Hostpanel.PluginSigner keygen`; the script prints the public key for the
host's trust list. Keys live outside the repository (`*.pem` and `*.key` are ignored); the release key is only the
repository secret below.

**CI** (`.github/workflows/`): `ci.yml` restores, builds (warnings are errors), tests and checks the staged package on a push to
`main` or `develop` and on every pull request, with no secrets. `release.yml` runs on a tag `vX.Y.Z`. Its `package` job
(no secrets) refuses a tag whose commit is not on `main`, builds, tests and stages the package with `scripts/package.sh`
(the tag's version, and the optional repository variable `PREVIEW_ORIGINS`). Its `sign` job runs in the protected `release`
environment, refuses a `HOSTPANEL_SIGNER_REF` variable that is not a full 40 character commit SHA, builds the pinned
PluginSigner tool, and only then writes the key (environment secrets `PLUGIN_SIGNING_KEY` and `PLUGIN_SIGNING_KEY_ID`) for the
signing step, signs, zips and attaches the signed zip and its checksum to a GitHub release. Without the key it fails
instead of shipping unsigned.

**Marketplace.** After the GitHub release the `publish` job uploads the signed zip, downloaded from that release, to the plugin marketplace
(`POST /v1/plugins/innovayse-sites/versions`). The plugin is published as **Free** under the official publisher and listed publicly. Pricing is a marketplace setting
and the workflow cannot change it. The plugin costs nothing; the Innovayse AI service it talks to is paid separately. Required configuration, by name only:

| Name | Kind | Where | Meaning |
|---|---|---|---|
| `HOSTPANEL_PLUGINS_API_KEY` | secret | `release` environment | Upload-only organization API key (`hpk_...`) of the official publisher. |
| `HOSTPANEL_PLUGINS_API_URL` | variable | organization or repository | The https origin of the marketplace API: an `innovayse.com` subdomain (`https://<name>.innovayse.com`), without a path, port or user info. |

The `sign` job refuses to start when either is missing or the URL is not an `innovayse.com` https origin, before anything
is signed or released, so publishing is never skipped silently. The key is read from the environment only and is never
printed. A re-run is safe: when the GitHub release for the tag already exists, the `plan` job skips building, signing and
creating it, and the `publish` job uploads the signed zip downloaded from that release, so the marketplace always gets the
same bytes. A `409 VERSION_ALREADY_PUBLISHED` counts as success only when the sha256 the marketplace reports for that
version equals the release asset's; a different package under the same version fails the job. A `201` whose version
status is `InReview` is reported as a warning and in the job summary: the version is stored but is not offered until a
marketplace administrator publishes it. Any other answer fails the job with the API's error type and detail, printed
inside a stop-commands block so server text cannot start a workflow command.

To retry only the upload for an existing release, run the `Release` workflow by hand (workflow_dispatch) from the tag ref
itself and enter the same tag as the `tag` input. It runs the `publish` job alone, in the `release` environment. Before the first release the owner reserves the id `innovayse-sites`
under the official publisher, sets its pricing to Free, accepts the publisher agreement and registers the signing
public key there.

## Local development against a Hostpanel checkout

Local development needs the Sites service and innovayse-ai running on a Docker network; without them the plugin has
nothing to talk to. Clone Hostpanel
(`git clone --recurse-submodules https://github.com/innovayse/hostpanel`) and set up its dev stack as its
`docker/README.md` says. Then, from this repository:

```bash
openssl genpkey -algorithm ed25519 -out ~/.config/innovayse/hostpanel-plugin/dev.pem   # once, outside any repository
cp dev/.env.example dev/.env          # fill in PLUGIN_SIGNING_KEY_ID, PLUGIN_PUBLIC_KEY_B64 and HP_ADMIN_TOKEN_FILE
PREVIEW_ORIGINS="https://*.sites.test" scripts/build-package.sh 0.1.0 ~/.config/innovayse/hostpanel-plugin/dev.pem innovayse-sites-dev
(cd /path/to/hostpanel/docker && docker compose -f docker-compose.shared.yml -f docker-compose.dev.yml \
  -f /path/to/hostpanel-sites/dev/hostpanel-overlay.yml up -d hostpanel-api)
HP_ADMIN_TOKEN_FILE=... scripts/install-dev.sh dist/innovayse-sites-0.1.0.zip
```

The overlay joins the API to the workspace network (`sites-api`, `ai-api`; set `WORKSPACE_NETWORK` if it is not
`innovayse_network`) and trusts the dev key as an operator key.
Then enter the settings; the plugin card's status line says "Connected" when both keys are accepted. The Sites service
(`innovayse-sites/backend`) and innovayse-ai are separate services; the plugin reaches them only over HTTP.

## Troubleshooting

- **Routes answer 404 / status "Setting … is missing or invalid":** a required setting is empty or invalid; the host does
  not activate the plugin until every required setting is set.
- **"SSH access to your hosting is not available":** the hosting server has no SSH key agent enabled (hostpanel admin →
  Servers → SSH), the product is not bound to the plugin, or the service is not active.
- **Credits not granted:** read the invoice's fulfilment records in the admin (each failed attempt keeps its error); a
  credits product without `metadata.credits` fails until it is fixed.
- **Refund refused with `REFUND_ADVICE_UNAVAILABLE`:** innovayse-ai did not answer the advice in time; the refund is
  blocked rather than guessed.
- **Chat says the AI "has reached its usage limit" or "is temporarily unavailable":** the model vendor throttled or
  failed and the tier had no other route to fall back to. Give the tier the sites product is bound to a secondary route
  (ai-admin → Tiers; Position 1, ideally on another vendor). innovayse-ai then logs
  `Turn answered by {Provider}/{Model} after {Fallbacks} fallback(s)`. The local stack seeds two routes
  (in the workspace's `dev/e2e-local/seed-ai-catalog.sql`); start the stub with `STUB_RATE_LIMIT_MODELS=claude-haiku-4-5` to watch the
  fallback answer.
- **Chat says "We have been notified and are fixing it":** a configuration problem on our side: a provider credential
  the vendor rejects, a model id it does not know, a vendor account out of credit, or a tier with no route. innovayse-ai
  logs `Route … is misconfigured (…)` at error level; the plugin logs the refusal at error level too.
