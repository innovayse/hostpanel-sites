# Sonik Builder: hostpanel plugin

Repository: github.com/innovayse/hostpanel-sites. Published by Innovayse; see [LICENSE](LICENSE).

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Writing and publishing plugins](https://hostpanel.innovayse.com/docs/developers/write-a-plugin) |
[Discord](https://discord.gg/KUdQxTkXHC)

Licence: see [LICENSE](LICENSE). The plugin is free: it is listed on the plugin marketplace as a Free plugin under the official publisher, with no licence key. Generating and editing sites uses the Sonik AI service, which is billed separately by its own plan.

A free, signed hostpanel plugin (`innovayse-sites`, manifest v2, type `App`) that runs the AI site builder inside a
hostpanel client panel: one site per live hosting service, a streamed chat with the AI, a private preview and a Publish
button. The plugin sells nothing. Each client connects their own account of the AI service once, with an API key of that
account, and the AI spends that account's credits. The live site and its private preview are two websites of the
customer's own hosting account: the plugin asks the host to create them, with a database each, and the preview opens in a
new tab through a short-lived link. hostpanel stays generic; everything specific to Innovayse lives here.

## Connecting an AI account

The builder of a client who has not connected one shows a "Connect your AI account" card:

1. The **connection code**, the client's owner reference (`{ownerPrefix}:{40 hex}`), with a link to
   `{aiAccountUrl}/api-keys?scope=<that code>`, where the client creates an API key scoped to the code.
2. A password input for the key. The plugin checks it with the AI service before keeping it: only a key the service
   accepts for this code is stored; a refused key says why, and when the check cannot be made nothing is stored.

The key is stored per client in the plugin store, encrypted with the host's ASP.NET data protection for that client's
owner reference alone. It is never sent back to a browser and never logged; the client sees its first 12 characters and
the date it was connected, and can replace it, disconnect it, or follow "Add credits" to the AI account address
(`aiAccountUrl`, see "Service addresses"). A chat always
uses the key of the client the host names for the call. Because the key is encrypted with the host's data protection
keys, keep those keys across restarts and moves (as the host requires for its own secrets); a key that no longer
decrypts counts as not connected and the client pastes a new one.

## What it does

| Host event / route | What the plugin does |
|---|---|
| `GET /ai-account` | The connection code, whether a key is connected, its prefix and date, and the links to the AI account (`ViewProductsServices`). |
| `POST /ai-account`, `POST /ai-account/disconnect` | Connects or replaces the client's key (`{ "key": "aik_..." }`), and forgets it (`PlaceNewOrders`, `strict` rate limit). |
| `POST /services/{serviceId}/site` | Creates the site in the customer's own hosting account, in recorded steps (see "How a site is created"). The first call carries the site name and address name; a failed or cut-off call is finished by the next one, which needs no body. |
| `GET /services/{serviceId}/site`, `…/site/versions` (`?page=`) | The site (no host, user, key, site id or owner) and its versions. |
| `GET /services/{serviceId}/site/state` | What the builder page's top line reads: site name and domain, live badge, the Publish button's visibility, label and `publishVersion`, `canPreview` (a version is on the private preview and the site has a preview address), the publish state and the sentence over the frame of the live site and of either admin (`canFrameAdmin`, `canFramePreviewAdmin` say which admins can be shown). Every value is read from the services; none is remembered. |
| `POST /services/{serviceId}/site/undo` | Puts the previous version back on the private preview; the live site is not touched (`strict` rate limit, `PlaceNewOrders`). |
| `POST /services/{serviceId}/site/preview-link` | Asks the site service for a short-lived, single-use link to the private preview and answers `{ "url", "expiresAt" }`; the builder's Preview action opens it in a new tab (`openUrlFrom: "url"`). The address is handed on only when its host is the site's own preview domain, its scheme is https (or the http of a dev domain) and it carries no user info. The link is a credential and is never logged (`strict` rate limit, `ViewProductsServices`). |
| `POST /services/{serviceId}/site/admin-link` | Asks the site service for a short-lived, single-use link that signs the owner in to the admin of the live site, for the email address the host has on file, and answers `{ "url", "expiresAt" }`; the builder's Site admin action opens it in a new tab and shows while a version is live. The address is handed on only when its host is the site's own live domain, under the same rules as the preview link. Neither the link nor the address is logged (`strict` rate limit, `PlaceNewOrders`). |
| `GET /services/{serviceId}/site/admin-frame` | The address the builder's preview block frames as its live admin (Admin, Live): a fresh single-use link under the same checks as `admin-link`, `{ "url" }`, issued with the client portal's https origin as `frameOrigin`, the only one that may frame the admin it opens. The `url` is null when the admin cannot be opened or `clientPortalUrl` names no https portal (`strict`, `PlaceNewOrders`). A site published with an older kit refuses the framed link until it is published again. |
| `GET /services/{serviceId}/site/admin-preview-frame` | The same for the admin of the private preview: needs an active hosting, a version on the preview, the preview domain and an https portal, sets `previewFrameOrigin` first as `preview-frame` does, asks `admin-link` with `"environment": "stage"`, and hands the `url` on only when it opens the preview domain; `{ "url" }`, null otherwise (`strict`, `PlaceNewOrders`). What is saved there stays on the preview: publishing does not carry it to the live site. |
| `GET /services/{serviceId}/site/preview-frame` | The address the builder's preview block frames as its second source: a fresh single-use link under the same checks as `preview-link`, `{ "url" }`, with a null `url` when the preview cannot be opened (`strict`, `ViewProductsServices`). First, when `clientPortalUrl` names an https portal whose origin the site does not carry as `previewFrameOrigin`, it sets that origin (`PUT /api/v1/sites/{id}/preview-frame-origin`); a failure there answers a null `url`, logged by code and status only. |
| `POST /services/{serviceId}/site/selection` | The chips of the elements a reader selected on the framed preview (innovayse/hostpanel#933): the claim `{ "releaseId", "ids" }` is page script output, checked for its exact shape, the release on the preview (409 otherwise) and each id a field or a section of that version; answers `{ "items": [{ "id", "label" }] }` labelled from the site service's copy only. A chat message with the same `selection` sets the site service's edit scope on that version before the turn, so a version that changes anything outside the selected sections (an element frees the section it is in) fails its `scoped-edit` check; a message without one ends the scope first (`strict`, `ViewProductsServices`). |
| `POST /services/{serviceId}/site/publish` | Publishes the version live on the preview to the live site (client button only; `strict` rate limit, `PlaceNewOrders`; the builder sends the `expectedVersion` it showed, from `publishVersion`). |
| `POST /services/{serviceId}/site/redeploy` | Deploys the version that is live again (same release, fresh deploy job), so platform deploy-layer changes reach the live site (client button "Redeploy live" with confirmation; `strict` rate limit, `PlaceNewOrders`; the builder sends the `expectedVersion` it showed, from `redeployVersion`, and anything but the live version is refused). |
| `POST` / `GET /services/{serviceId}/site/chat`, `GET …/site/chat/status`, `POST …/site/chat/reset` | Streams an AI turn (a message of at most 8000 characters; `heavy` rate limit) into the host's chat block, with the client's own key, which then reads the site and its versions again (chat `refresh`, innovayse/hostpanel#778); keeps the last 40 messages; after a turn whose stream was cut off (a reload), the history and the status read the conversation from the AI service, show that it still runs and keep its answer once it has ended; starts a new conversation. |
| `GET /dashboard`; admin `GET /overview`, `GET /services/{serviceId}`, `POST /services/{serviceId}/rollback`, `POST /services/{serviceId}/access/allow`, `POST /services/{serviceId}/access/remove`; client `POST /services/{serviceId}/site/versions/restore` | Dashboard card (AI account state, sites), admin overview (status and version; the status and its fix-it sentence are the status check in the admin's language, keys are never shown), admin service panel of the service's client with a rollback of the live site and the client's access to the builder (opening or closing it writes the site service's launch allow-list, which matters only while that service enforces it); restore puts any earlier version on the preview. |
| Host status line (`IPluginStatus`) | The same connection check, in English, for the plugins page. It asks the site service whether it takes the plugin's key, and the AI service's key routes for the refusal they give a call without a key; it reads no client's data, and its sentences name the "site service" and the "AI service", never the services behind them. |

The client area also gets a full-width builder page, `/services/{serviceId}/builder` (`ui.client.pages`, layout `workspace`, permission `ViewProductsServices`), drawn from `package/views/builder.json`: a header with the state badges, Preview (opens the private preview in a new tab) and Publish, then a split of the chat, versions and domain tabs beside a frame of the live site.

Routes are declared in `plugin.json` under `api.client` and `api.admin` (the SDK endpoint contract), and the manifest
declares the `endpoints` capability, without which the host serves the plugin no routes and no UI. The host
matches a request by area, method and template and hands the declared template back in `PluginCall.Route`; the plugin
dispatches on that triple (`Application/Endpoints/Constants/RouteTemplates.cs`). A body is read only when sent as `application/json` and at most
64 KB. A problem answers a snake_case code (the sentence key: `site.notFound` is `site_not_found`) and the sentence in the
caller's language as its detail. Routes have no ids, so the views in `package/views` name a route by method and path
(`PluginViewRoute`: `{ "method": "post", "path": "/services/{serviceId}/site/publish" }`), written exactly as declared;
the area is that of the page or slot showing the view, and each `{serviceId}` is filled from the slot context key the
widget asks for (`contextKeys`).

**Host requirements.** A Hostpanel build that serves the `endpoints` capability, client plugin pages and slots, plugin
hosting access (SSH access, and websites and databases of a client's hosting account through `IPluginHostHostingApi`,
manifest `hostAccess` `ssh`, `websites` and `databases`), and the action member `openUrlFrom` (innovayse/hostpanel#1333)
that opens an address from a route's reply in a new tab, and accepts manifest `sdkVersion` `1.0`. A host without the
hosting capability makes creating a site answer one sentence and issues nothing.

### Host version

The plugin needs Hostpanel 0.20.0 or later, the first release whose preview block takes sources in groups (the builder's Site and Admin, each Live or Preview); an older host refuses the builder's view. The plugin is built on Hostpanel.Sdk 3.22.0, which Hostpanel 0.15.0 ships. It adds `PluginCompanionHostnames.For` and the hosting capabilities' `SharedZones`, which name the stage website (`intera.sites.example.net` under the shared zone `sites.example.net` gets `intera-stage.sites.example.net`; every other domain keeps `preview.<domain>`, and a site keeps the name stored for it). The stat block `toneWhen` (3.20.0) colours the admin overview's Status badge, and the package records `sdkPackageVersion` `3.22.0`, so a host that ships an older SDK refuses the install instead of failing to load it. The SDK still offers the optional product catalog the admin overview names products from and the hosting access that reports the PHP
command line of a website (`PluginWebsite.PhpCliPath`). `minHostVersion` in `package/plugin.json` is `0.20.0`. When the required host release changes,
change `minHostVersion` and the constant `RequiredHostVersion` in
`tests/Innovayse.Hostpanel.Plugins.Sites.Tests/ReleaseMetadataTests.cs` together, and this paragraph with them.

### How a site is created

Before anything is issued or created, the plugin reads what the service's hosting can do
(`GetHostingCapabilitiesAsync`): SSH, websites and databases must all be offered and a PHP version of 8.3 or newer must
exist (the highest offered is used). A host without the hosting capability, or an account that lacks one of them,
answers one sentence and leaves nothing behind. Then, each step recorded in the plugin store so a failed or cut-off call
is finished by the next one from where it stopped:

| Recorded state | Reached when |
|---|---|
| `Creating` | The call began; the site may exist in the site service. |
| `Targeted` | The host issued one SSH deploy key for the account, the site service holds it, and the site's target is set with the preview domain `preview.<domain>`. |
| `WebsitesReady` | The live website (`<domain>`, document root `sites/live/current/public`) and the preview website (`preview.<domain>`, `sites/preview/current/public`) exist; both document roots may be links the deployer switches. |
| `LivePrepared` | The live environment has its database and the site service prepared it. |
| `Ready` | The preview environment has its database and is prepared. |

A database's password is returned by the host once, when it creates the database. The plugin hands it to
the site service in the same call and keeps it nowhere. A database an earlier attempt left behind answers no password, so
it is removed and made again; when preparing fails, the fresh database is removed. A key whose binding failed is revoked,
and one whose revoke failed too is recorded first and revoked by the next attempt. A record stored by 1.x as
`StageBound` reads as `Creating`: such a creation starts over without a second site.

The owner of a hostpanel client is `{ownerPrefix}:{first 40 hex of SHA-256(ClientRef)}`, where `ClientRef` is the host's
plugin-scoped reference to the client.

## Brand assets

The plugin icon (`package/icon.svg`), the cover and the screenshots use the Sonik mark, the one the Sonik website uses. The drawing is unchanged; the icon sets it on a white rounded tile so it reads on light and dark pages. The cover and screenshot sources are in `design/` and the images in `package/screenshots/` are rendered from them at 1600 by 1000.

## Settings (admin → Apps & Integrations → Sonik Builder)

| Key | Type | Meaning |
|---|---|---|
| `sitesApiKey` | secret, required | A site service Owner key with `sites:publish`. |
| `nameservers` | textarea | One per line, shown on the Domain tab. |
| `previewPort` | number | Optional, 1-65535: the port the live site's address carries. Only for a hosting stand-in that serves the sites on a non-default port; a stand-in that is not one of the customer's hosting services needs its origin in the package's `PREVIEW_ORIGINS` with the same port (`https://*.sites.example.com:8443`). The private preview's own link comes from the site service with its port. Leave empty when sites answer on 443. |
| `clientPortalUrl` | url | Optional. The host's client portal address (its `ClientBaseUrl`). Its https origin (`https://host[:port]`, lowercase, path dropped) is the only one the site service lets frame the private preview: before the builder frames the preview, the plugin sends it with `PUT /api/v1/sites/{id}/preview-frame-origin` when the site does not carry it yet. An http address, or none, sends nothing, and the preview is not framed. |
| `upstreamTimeoutSeconds` | number | 1-120, default 20. Bounds every call to the site service and the AI service, the start of a chat turn, and each silence inside a chat stream (a stream quiet for longer is ended). The AI service sends a keepalive every 15 s (its `ChatOptions.KeepAliveSeconds` default), so keep this above that interval. |

### Service addresses

These four keys are not on the settings page. Each has a built-in default, used while no value is set.

| Key | Default | Meaning |
|---|---|---|
| `sitesApiBaseUrl` | `http://sites-api:8080` | The site service API (https, or http to a container name or a `.local`/`.test` host). |
| `aiApiBaseUrl` | `http://ai-api:5101` | The AI service API, under the same rule. The plugin holds no key of its own for it: every call carries the key of the client it serves in `X-AI-Key` (`POST /v1/key/sites/chat`, `GET /v1/key/sites/conversations/{id}`). |
| `ownerPrefix` | `hp1` | 1-16 lowercase letters or digits. **Never change it once clients have sites or keys.** |
| `aiAccountUrl` | `https://sonik.innovayse.com` | The https address where clients manage their AI account: the builder links to `{aiAccountUrl}/api-keys?scope=...` to create a key and to `{aiAccountUrl}` to add credits. For the links to open, the address's origin must be in the package's `externalOrigins` (`PREVIEW_ORIGINS`, see "Build, test, sign and package"). |

To override one, set it in the host's configuration, section `integration:innovayse-sites`; as an environment variable of
the host, for example `integration__innovayse-sites__sitesApiBaseUrl=https://sites.example.com`. A value that is set but
not valid is refused by its key name.

**After an upgrade from a version before 3.0.1** the values once saved on the settings page are still stored, and the host
lets a stored value win over its configuration. To change one there, delete its row from the host's `Settings` table (key
`integration:innovayse-sites:<setting>`), set the new value in the configuration and restart the host.

**Product binding is the host's, not a plugin setting.** On hostpanel's Plugins page the operator binds the plugin's slot
widgets (the client service tab `site` and the admin service panel `site`) to the hosting product(s) a site is built on,
because the host issues SSH access and creates websites and databases (`IssueSshAccessAsync`,
`EnsureWebsiteAsync`, `EnsureDatabaseAsync`) only for a service whose product is bound that way. The live site and the
private preview are both on the customer's own hosting service, and Hostpanel opens links and the frame on the reader's own
service domains, so the package declares no fixed origins. This needs a Hostpanel version that accepts service domains for
plugin links; an older one shows blank links. A widget never bound falls back to the manifest's `productIds`, which this manifest leaves empty (every
product). The plugin keeps no list of its own: a route accepts a service of the caller that already holds a site, or one for
which the host grants hosting access (the host refuses it for a service whose product is not bound), and answers a note
on the AI site tab for any other. The `prodProductIds` setting of 2.6.0 and earlier is no longer read. An older install's
`bound_products` value is no longer read either.

**There is no stage product any more.** The 1.x setting `stageProductIds` and the AI Hosting stage product are gone: remove
the stage product from the storefront group, and the setting is ignored where it is still stored.

When the host refuses hosting access, creating a site answers one sentence per reason: not bound for AI sites (409, contact
support), service not found (404), service not active (409), SSH key or database limit reached (409), hosting server
not answering (503, try again later), a website the host cannot accept (409, contact support), an address that belongs
to another website of the account (409).

## Products to create in hostpanel

The plugin needs only a hosting product; it sells no product of its own, and AI credits are bought on the AI service's
own site, never in hostpanel. The name and SKU below are examples.

- **AI Hosting**: shared hosting (live), SKU `isites.prod`.

The hosting product needs a **package name** and a **server group** with a hosting server that offers SSH, websites and
databases and PHP 8.3 or newer, or hostpanel cannot create its account and the plugin cannot build on it. hostpanel never
invents a hosting username, so an accepted or paid order leaves the hosting service **Pending** on purpose: the client
finishes it from the client area (dashboard alert "needs setup" → **Complete setup**: domain, username, password), and that
creates the account and makes the service Active. An admin can do the same from the service page (fill domain and
username, then **Create**). The site builder tab works once the hosting service is Active and has a domain, so tell
clients in the product description to complete the setup after paying.

## Install from the signed package

1. Download `innovayse-sites-<version>.zip` (and its `.sha256`) from the repository's GitHub release.
2. Make Hostpanel trust the release key: the maintainers publish its key id and public key; an operator adds them as
   `PluginSigning__OperatorKeys__0__KeyId` and `PluginSigning__OperatorKeys__0__PublicKey` (base64 of the 32-byte public
   key) unless they already ship in Hostpanel's `PluginSigning:MaintainerKeys`. Outside Development and Testing an
   unsigned or unknown-key package is refused.
3. Admin -> Plugins -> upload the zip (or place it in the install folder); an upgrade is staged and applied on restart.
4. Admin -> Apps & Integrations -> Sonik Builder: enter the settings above and enable it.
5. Admin -> Plugins: bind the slot widgets to the hosting products (see "Product binding").

## Build, test, sign and package

Naming is `Innovayse.Hostpanel.Plugins.<Name>`: the host reserves the `Innovayse.Hostpanel.` assembly prefix for its own assemblies and carves out exactly this plugin namespace, so an official plugin ships as `Innovayse.Hostpanel.Plugins.<Name>.dll`.
Projects: `src/Innovayse.Hostpanel.Plugins.Sites` and `tests/Innovayse.Hostpanel.Plugins.Sites.Tests`; the plugin id stays `innovayse-sites`.

The plugin references the hostpanel SDK as the NuGet package `Hostpanel.Sdk` (renamed from `Innovayse.SDK` in 3.0.0) from
nuget.org (`nuget.config` lists no other source apart from a commented local line for an unreleased build), pinned to one
exact version, `[3.20.0]`, in `Directory.Packages.props` (`ExcludeAssets="runtime"` in the plugin: the host loads its own
SDK). 3.20.0 adds the stat block `toneWhen` the admin overview colours its Status badge with; 3.19.0 adds nothing this plugin calls; 3.18.0 adds the optional `IPluginHostCatalogApi` (product names for an admin call) on top of 3.16.0, which brings the PHP command line of a website on top of `IPluginHostHostingApi` (from 3.9.0) and the `openUrlFrom` view action member. The pin never goes above the SDK that released hosts ship (Hostpanel 0.12.0 and later ship 3.20.0), because a plugin built on a newer SDK does not load on a host with an older one; raise it only together with a code change that needs the newer SDK and a matching `minHostVersion`. A plugin built on SDK 3.x does not load on a host that ships SDK 2.x. No project or path outside this repository is
referenced. Dependencies are updated by hand with the code that needs them; no bot opens pull requests here.

Code layout (details in [rules/plugin.md](rules/plugin.md)): `Domain` (owner references, the client's AI key and account address, site shapes),
`Application` (`SitesPlugin`, the routes, the settings and the `ISitesApi` / `IAiSitesApi` / `IAiKeyProtector` ports),
`Infrastructure` (the two HTTP clients, the key encryption and the settings reader). `LayerDependencyTests` pins that dependencies point
inward. The rules every change follows are in [rules/](rules/README.md) and [CONTRIBUTING.md](CONTRIBUTING.md).

```bash
scripts/test.sh                            # all tests, in a throwaway SDK container (no host dotnet needed)
sh scripts/tests/build-package-origins-test.sh
scripts/build-package.sh 1.0.0 /path/to/signing.key <key-id>   # PREVIEW_ORIGINS is optional
```

`build-package.sh` is the local flow. It publishes the plugin in a throwaway container and stages `out/innovayse-sites` with
`scripts/package.sh` (the plugin DLL only, no SDK copy, plus `package/` with its `icon.svg` and its `screenshots/` images, `LICENSE` and `CHANGELOG.md`; the editable source of the cover is `design/sites-cover.svg` and is not packaged), which fills in
the version and, when `PREVIEW_ORIGINS` is set, extra origins the links may open (the AI account's origin belongs here, or its links are not shown; optional:
each `https://host` or `https://*.domain` with an optional port; an http or malformed entry is refused). Leave it empty for a
package that works on every Hostpanel install: the manifest then keeps an empty `externalOrigins` list and the host opens the
links on the reader's own hosting service domains. The manifest also declares `"frameSubdomains": ["preview", "stage"]`, so the host
frames the private preview at `preview.<domain>` of those same domains, or, from 0.15.0 on, at the stage companion
`<label>-stage.<zone>` of a domain one label under a shared zone the operator set in `hosting.shared_zones`. The script signs it with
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
and the workflow cannot change it. The plugin costs nothing; the Sonik AI service it talks to is paid separately. Required configuration, by name only:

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

Local development needs the Sites service and the AI service running on a Docker network; without them the plugin has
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

The overlay joins the API to the Docker network that holds the site service and the AI service (set
`WORKSPACE_NETWORK` if it is not `innovayse_network`) and trusts the dev key as an operator key.
Then enter the settings; the plugin card's status line says "Connected" when the site service takes its key and the AI service answers. The site service
and the AI service are separate services; the plugin reaches them only over HTTP.

## Troubleshooting

- **Routes answer 404 / status "Setting … is missing or invalid":** a required setting is empty or invalid; the host does
  not activate the plugin until every required setting is set. The named key may be one of the "Service addresses": it is
  not on the settings page, so correct it as described there.
- **"Your hosting cannot take the AI site":** the host offers no hosting access, or the account lacks SSH, websites or
  databases (hostpanel admin → Servers; the product is not bound to the plugin; the service is not active). **"Your hosting
  offers no PHP 8.3 or newer":** the server's PHP versions; the plugin uses the highest offered.
- **A client's key is refused on connect:** "issued for another account" means the key's scope is not the connection code
  the builder shows; the client creates a key for that code. "Could not be checked" means the AI service did not answer
  the check; nothing was stored.
- **Chat asks to connect the AI account although the client did:** the stored key no longer decrypts (the host's data
  protection keys changed); the client pastes a key again.
- **No "Create a key" or "Add credits" link:** build the package with the origin of the AI account address
  (`aiAccountUrl`, see "Service addresses") in `PREVIEW_ORIGINS`.
- **Chat says the AI "has reached its usage limit" or "is temporarily unavailable":** the model vendor throttled or
  failed and the tier had no other route to fall back to. Give the tier the sites product is bound to a secondary route
  (in the AI service's admin, under Tiers; Position 1, ideally on another vendor). The AI service then logs
  `Turn answered by {Provider}/{Model} after {Fallbacks} fallback(s)`.
- **Chat says "We have been notified and are fixing it":** a configuration problem on our side: a provider credential
  the vendor rejects, a model id it does not know, a vendor account out of credit, or a tier with no route. The AI service
  logs `Route … is misconfigured (…)` at error level; the plugin logs the refusal at error level too.
