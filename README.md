# Sonik Builder: hostpanel plugin

Repository: github.com/innovayse/hostpanel-sites. Published by Innovayse; see [LICENSE](LICENSE).

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Writing and publishing plugins](https://hostpanel.innovayse.com/docs/developers/write-a-plugin) |
[Discord](https://discord.gg/KUdQxTkXHC)

Licence: see [LICENSE](LICENSE). The plugin is free: it is listed on the plugin marketplace as a Free plugin under the official publisher, with no licence key. Generating and editing sites uses the Sonik AI service, which is billed separately by its own plan.

A free, signed hostpanel plugin (`innovayse-sites`, manifest v2, type `App`) that runs the AI site builder inside a
hostpanel client panel: one site per live hosting service, a streamed chat with the AI, a private preview and a Publish
button. The owner of the Hostpanel connects their Sonik AI account once and sells AI credits to clients, who buy them in
the panel; the AI spends the client's credits from the owner's account. The live site and its private preview are two websites of the
customer's own hosting account: the plugin asks the host to create them, with a database each, and the preview opens in a
new tab through a short-lived link. hostpanel stays generic; everything specific to Innovayse lives here.

## The owner's Sonik AI account

The AI is paid from one account of the AI service: the Hostpanel owner's. On the plugin's admin page the owner presses
"Connect Sonik AI": the plugin opens a device session, shows a short code and a button to the approval page, and takes the
panel key the AI service sends once the owner approved there. The key and the device code are stored plugin-wide, encrypted
with the host's ASP.NET data protection; neither reaches a browser or a log. Keep the host's data protection keys across
restarts and moves; a key that no longer decrypts counts as not connected and the owner connects again. The session is
polled while the admin page reads the connection.

The AI service gives each panel a prefix for its owner references. Sites made before the connection are under the
`ownerPrefix` setting (`hp1`); when the account gives another prefix and sites under the old one exist, the connection is
refused, because they would lose their owner. When the installation already uses a prefix (from an earlier connection, or
sites under `ownerPrefix`), the plugin sends it as `previousPrefix` so that its organization gets it back. A new site can
be created only after the first connection.

While the panel is not connected no pack is on sale, because a paid one could not be delivered: disconnecting takes them off
sale and connecting puts back those that were on sale (a pack saved meanwhile waits too). A change the host refuses is
repeated the next time the admin page reads the connection. Connecting another organization (told apart by the prefix)
while clients of the previous one still hold unused credits, or while that could not be read, connects nothing until the
owner presses "Switch anyway": those credits stay with the previous account. Connecting the previous organization again asks
nothing.

The admin page shows the balance, the credits sold to clients and not used yet, the credits used this month, a link to add
credits, warnings when the balance is below the owner's threshold or below the sold credits, and the clients' balances.
It names each client by the display name the host has (the company, else the person), kept when the client uses the
builder, else by the client number of a delivered pack, else by the start of the owner reference. Only that name and number
are kept, plugin-wide, in 16 shared records (the store holds 1000 keys); a full record takes no further client.

## Selling AI credits

On the admin page the owner keeps credit packs (key, name, credits, price, on sale or hidden; at most six on sale), a
welcome gift for a new client and the low balance threshold. A pack is one of the plugin's offers in the host's catalogue,
with its credits in the offer metadata. One client credit is one AI service credit; the plugin holds no balance, the AI
service does.

A client sees their credits in the builder's Credits tab and on the service's AI site tab, and buys a pack through the
host's checkout. A paid invoice grants the pack's credits with a reference derived from the invoice, the product and the
client, so a repeated delivery changes nothing; a delivery that cannot be made now is thrown back to the host to repeat.
The host gives up after a few attempts (about an hour) and marks the delivery Failed: after a longer outage, open the
invoice in the Hostpanel admin and press Retry on its fulfilment record.
The same holds when the key is revoked on Sonik AI: packs stay on sale until the owner disconnects or connects again, so connect first
and then retry the failed records.
A refund takes back unused credits in the share the money refunded is of what the client gave for the invoice (its total and any account credit applied), and the refund advice caps a
refund at that sum less the money of the credits used (priced with the invoice's tax) and less earlier refunds.
The host does not say which line was refunded, so on an invoice with other lines (hosting, a domain) the share is
proportional: refunding only the other line also takes back part of the unused credits. Refunding the pack alone takes back
less than the money returned in that case. When one of two packs on an invoice is used up, its share is taken from the unused
credits of the other.
Credits held by an answer the AI is writing count as used in the advice. A refund that meets them takes what it can and is
thrown back to the host, so the rest is taken on a repeat.
A client out of credits is told to buy more; when the owner's balance is short or the panel is not connected, the client only reads that
the AI is temporarily unavailable.

## What it does

| Host event / route | What the plugin does |
|---|---|
| `GET /credits` | The client's AI credits and the packs on sale with their checkout paths; grants the welcome gift on the first visit (the dashboard card does so only for a client with a service; `ViewProductsServices`). |
| admin `GET`/`POST /connection`, `POST /connection/disconnect`, `POST /connection/switch`, `GET /account`, `GET /clients`, `GET`/`POST /packs`, `POST /packs/remove`, `GET`/`POST /selling` | The owner's connection to the AI service, balance, clients' balances, credit packs and settings. |
| Fulfilment (`fulfilment` capability) | Grants the credits of paid packs, advises on refunds and takes unused credits back. |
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
| `POST` / `GET /services/{serviceId}/site/chat`, `GET …/site/chat/status`, `POST …/site/chat/reset` | Streams an AI turn (a message of at most 8000 characters; `heavy` rate limit) into the host's chat block, with the owner's panel key for the client's credits; the builder then reads the site and its versions again (chat `refresh`, innovayse/hostpanel#778); keeps the last 40 messages; after a turn whose stream was cut off (a reload), the history and the status read the conversation from the AI service, show that it still runs and keep its answer once it has ended; starts a new conversation. |
| `GET /dashboard`; admin `GET /overview`, `GET /services/{serviceId}`, `POST /services/{serviceId}/rollback`, `POST /services/{serviceId}/access/allow`, `POST /services/{serviceId}/access/remove`; client `POST /services/{serviceId}/site/versions/restore` | Dashboard card (AI credits, sites), admin overview (status and version; the status and its fix-it sentence are the status check in the admin's language, keys are never shown), admin service panel of the service's client with a rollback of the live site and the client's access to the builder (opening or closing it writes the site service's launch allow-list, which matters only while that service enforces it); restore puts any earlier version on the preview. |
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

**Host requirements.** A Hostpanel build that serves the `endpoints` and `fulfilment` capabilities, client plugin pages
and slots, plugin hosting access (SSH access, and websites and databases of a client's hosting account through
`IPluginHostHostingApi`), selling through `IPluginHostSalesApi` (manifest `hostAccess` `ssh`, `websites`, `databases` and
`sales`), and the action member `openUrlFrom`, and accepts manifest `sdkVersion` `1.0`. A host without the hosting
capability makes creating a site answer one sentence and issues nothing.

### Host version

The plugin needs Hostpanel 0.23.0 or later, the first release with plugin offers and the fulfilment this plugin uses, and
is built on Hostpanel.Sdk 3.24.0. The package records `sdkPackageVersion` `3.24.0`, so a host that ships an older SDK
refuses the install instead of failing to load it. `minHostVersion` in `package/plugin.json` is `0.23.0`. When the required
host release changes, change `minHostVersion` and the constant `RequiredHostVersion` in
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

These three keys are not on the settings page. Each has a built-in default, used while no value is set.

| Key | Default | Meaning |
|---|---|---|
| `sitesApiBaseUrl` | `http://sites-api:8080` | The site service API (https, or http to a container name or a `.local`/`.test` host). |
| `aiApiBaseUrl` | `http://ai-api:5101` | The AI service API, under the same rule. It is no setting: every key call carries the panel key of the connected owner in `X-AI-Key` (`/v1/key/panel…`, `POST /v1/key/sites/chat`, `GET /v1/key/sites/conversations/{id}`); the connect session calls (`/v1/panel-connect/…`) carry none. |
| `ownerPrefix` | `hp1` | 1-23 lowercase letters, digits, underscores or dashes: the prefix of sites made before the first connection; the connected account gives the one in use. **Never change it once sites exist.** |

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
service domains; the only fixed origin the package declares is the AI account's. This needs a Hostpanel version that accepts service domains for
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

The plugin needs a hosting product to build sites on. Its credit packs are products it creates itself from the admin
page. The name and SKU below are examples.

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
exact version, `[3.24.0]`, in `Directory.Packages.props` (`ExcludeAssets="runtime"` in the plugin: the host loads its own
SDK). 3.24.0 adds plugin offers (`IPluginHostSalesApi`) and the `fulfilment` capability this plugin sells credits with. The pin never goes above the SDK that released hosts ship (Hostpanel 0.23.0 ships 3.24.0), because a plugin built on a newer SDK does not load on a host with an older one; raise it only together with a code change that needs the newer SDK and a matching `minHostVersion`. A plugin built on SDK 3.x does not load on a host that ships SDK 2.x. No project or path outside this repository is
referenced. Dependencies are updated by hand with the code that needs them; no bot opens pull requests here.

Code layout (details in [rules/plugin.md](rules/plugin.md)): `Domain` (owner references, the panel key and shapes, site shapes),
`Application` (`SitesPlugin`, the routes, the settings and the `ISitesApi` / `IAiSitesApi` / `IPanelApi` / `IPanelSecretProtector` ports, fulfilment),
`Infrastructure` (the HTTP clients, the secret encryption and the settings reader). `LayerDependencyTests` pins that dependencies point
inward. The rules every change follows are in [rules/](rules/README.md) and [CONTRIBUTING.md](CONTRIBUTING.md).

```bash
scripts/test.sh                            # all tests, in a throwaway SDK container (no host dotnet needed)
sh scripts/tests/build-package-origins-test.sh
scripts/build-package.sh 1.0.0 /path/to/signing.key <key-id>   # PREVIEW_ORIGINS is optional
```

`build-package.sh` is the local flow. It publishes the plugin in a throwaway container and stages `out/innovayse-sites` with
`scripts/package.sh` (the plugin DLL only, no SDK copy, plus `package/` with its `icon.svg` and its `screenshots/` images, `LICENSE` and `CHANGELOG.md`; the editable source of the cover is `design/sites-cover.svg` and is not packaged), which fills in
the version and, when `PREVIEW_ORIGINS` is set, adds extra origins the links may open to the shipped `https://sonik.innovayse.com` (optional:
each `https://host` or `https://*.domain` with an optional port; an http or malformed entry is refused). Leave it empty for a
package that works on every Hostpanel install: the host also opens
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
- **The connection is refused over the prefix:** sites here were made under another owner reference prefix; connect the
  account that owns it, or have the AI service reserve it for this account.
- **A paid pack was not delivered:** the invoice's fulfilment record is Failed; fix the cause and press Retry on the invoice.
- **Clients read that the AI is temporarily unavailable:** the panel is not connected, the owner's balance is out, or the
  AI service refuses the key; the admin page says which, and the host log has the reason.
- **The approval or "Add credits" link does not open:** the AI service's web address is not an https origin in the package's
  `externalOrigins`; add it with `PREVIEW_ORIGINS`.
- **Chat says the AI "has reached its usage limit" or "is temporarily unavailable":** the model vendor throttled or
  failed and the tier had no other route to fall back to. Give the tier the sites product is bound to a secondary route
  (in the AI service's admin, under Tiers; Position 1, ideally on another vendor). The AI service then logs
  `Turn answered by {Provider}/{Model} after {Fallbacks} fallback(s)`.
- **Chat says "We have been notified and are fixing it":** a configuration problem on our side: a provider credential
  the vendor rejects, a model id it does not know, a vendor account out of credit, or a tier with no route. The AI service
  logs `Route … is misconfigured (…)` at error level; the plugin logs the refusal at error level too.
