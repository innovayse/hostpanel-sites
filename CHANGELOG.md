# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [4.0.0] - 2026-12-30

### Added

- The owner of the Hostpanel connects their Sonik AI account on the plugin's admin page ("Connect Sonik AI"): approve the shown code on Sonik AI and the panel is connected. The page shows the balance, the credits sold to clients and not used yet, the credits used this month, warnings when the balance is low, and each client's balance by the client's name or number.
- The owner sells AI credits: credit packs with their own price, a welcome gift for new clients and a low balance threshold. A paid pack is delivered to the client's balance; a refund takes back unused credits, and a refund is capped at the money of the unused ones, across all packs of the invoice, with the reason in the admin's language. The gift goes to clients who have a service.
- Clients see their AI credits and buy packs in the builder's Credits tab.
- Packs are off sale while Sonik AI is not connected and return once it is. Connecting another organization while clients of the previous one hold unused credits needs a confirmation.
- Deliveries that failed during a long outage are retried by hand from their invoices.

### Changed

- The AI is paid from the owner's Sonik AI account; a client's chat spends that client's credits.
- A pack on the Credits tab shows its name once with its price, and its credits only when the name does not state them.
- A new site can be created only after the panel was connected once, because the connected account names the owners of sites.
- The plugin needs Hostpanel 0.23.0 or later and is built on Hostpanel.Sdk 3.24.0. It declares the `fulfilment` capability and the `sales` host access.
- The package's `externalOrigins` lists `https://sonik.innovayse.com`; `PREVIEW_ORIGINS` adds to it.

### Removed

- Clients no longer connect their own AI account: the routes `/ai-account` and `/ai-account/disconnect`, the key form and the `aiAccountUrl` setting are gone. A key stored by an earlier version is deleted the next time its client uses the builder.

### Upgrade notes

- Update Hostpanel to 0.23.0 or later before this version of the plugin.
- After the upgrade, set the client portal URL, connect Sonik AI on the plugin's admin page and add credit packs. Until then clients read that the AI is temporarily unavailable, and new sites cannot be created.
- Clients' own AI accounts are not used any more; their remaining credits stay on Sonik AI.
- Sites made before keep their owners: connect an account that reserves the prefix those sites use (`hp1` unless `ownerPrefix` was changed), or the connection is refused.

## [3.3.1] - 2026-12-28

### Fixed

- 3.3.0 could not be installed: Hostpanel refused the package because one preview source had a capital letter in its id. Everything 3.3.0 describes arrives with this version.

### Upgrade notes

- Update Hostpanel to 0.20.0 or later before this version of the plugin. Go straight to 3.3.1; 3.3.0 does not install.

## [3.3.0] - 2026-12-28

### Added

- The builder shows the admin of the preview too. The switches over the frame are Site or Admin, and for each Live or Preview. What you save in the preview's admin changes only the preview: publishing does not carry it to the live site. New route `GET /services/{serviceId}/site/admin-preview-frame`.

### Changed

- The plugin needs Hostpanel 0.20.0 or later, the first release whose preview block takes sources in groups.

### Upgrade notes

- Update Hostpanel to 0.20.0 or later before this version of the plugin.
- The preview's admin opens once the site has a new version on its preview.

## [3.2.0] - 2026-12-28

### Added

- The builder shows the site's admin beside Live and Preview: the Admin switch signs the owner in and opens the admin inside the builder, on a computer and on a phone. It appears once a version is live. The Site admin button still opens it in a tab of its own (#90).
- A whole section can be selected on the preview, as well as a text or a picture in it. The buttons under the selection start the message for you: change the text, the picture, the link or the look, add, move or remove (#91).

### Changed

- A selection now says where to work, and your message says what to change. Before, only the selected text or picture could change, and any other request failed its check. Everything outside the selected sections still stays as it was (#91).
- The plugin needs Hostpanel 0.19.0 or later, the first release that can show a page the owner works in inside the builder.

### Upgrade notes

- A site published before this release may not open its admin inside the builder. Publish it once more; the line over the admin says so too.
- Whole sections can be selected once the site has a new version on its preview.

## [3.1.5] - 2026-12-28

### Changed

- The steps of a reply tell apart looking through the site ("Looking through your site…"), reading it and adding a picture. They used to share one row or read "Working on your site…".

### Fixed

- The AI's own note of what it did not build no longer shows as "Working on your site…": it changes nothing on the site.

## [3.1.4] - 2026-12-28

### Fixed

- The fields that take a version number start at 1 and no longer accept a negative number. This uses `min`, which Hostpanel 0.17.0 adds; an older Hostpanel ignores it.
- The name of a site, a version number and the API key show a hint while their field is empty.

## [3.1.3] - 2026-12-27

### Changed

- The AI account form no longer says that a site needs a top-up first: the free daily credits now cover a small site, and a larger one can take more.

### Fixed

- The card of a finished version ends the version's own message with a full stop before the next sentence ("…editable menu. Nothing is published yet.").

## [3.1.2] - 2026-12-26

### Changed

- Creating a site takes one press (#83). The page repeats the create call by itself until the site is ready and shows the step under way ("Setting up your site: step 2 of 4"); **Finish setup** stays for a setup that was interrupted and also needs one press. This uses `repeatUntil`, which Hostpanel 0.16.1 adds; an older Hostpanel ignores it and asks for a press per step, as before.
- `POST /services/{serviceId}/site` answers a `message` with the step when steps are left.

## [3.1.1] - 2026-12-26

### Changed

- The AI account form says that building a site usually takes more than the free daily credits, so the account is topped up first (#84).
- While a site is being set up, the finish button names the step it goes on from ("Finish setup (step 2 of 4)") and the notice says that several presses are needed (#83).

### Fixed

- The builder's live frame stays empty until a version is published. It used to load the domain at once, which showed a browser error or the hosting server's default page (#82). `GET /services/{serviceId}/site` answers `prodUrl: null` while no version is live.
- The builder's top line reads "Being set up" instead of "No site yet" while a site's creation is pending (#83).
- A turn that stops part way for lack of AI credits says so and gives the AI account address while the client watches it, and keeps both in the chat (#84). A turn that ends after the client left the page still shows only the AI's own notice.

## [3.1.0] - 2026-12-26

### Added

- The admin service panel shows whether the site builder is open for the service's client, with **Open builder** and **Close builder**. They put the client on the site service's launch allow-list or take them off it, so an operator needs no other tool. A closed client's published sites stay live. New admin routes `POST /services/{serviceId}/access/allow` and `POST /services/{serviceId}/access/remove`.

### Fixed

- A client the site service has not admitted to its launch allow-list no longer sees "try again shortly": creating the site, the builder chat and every other site call answer 403 with a sentence asking them to contact support (#80). The admin service panel warns the operator that the client is not admitted yet.

## [3.0.1] - 2026-12-25

### Changed

- The settings page no longer asks for the site service address (`sitesApiBaseUrl`), the AI service address (`aiApiBaseUrl`), the owner prefix (`ownerPrefix`) or the AI account address (`aiAccountUrl`). Each has a built-in default (`http://sites-api:8080`, `http://ai-api:5101`, `hp1`, `https://sonik.innovayse.com`). A value stored by an earlier version still wins, then one set in the host's configuration, so an installed copy keeps its owner prefix and addresses.
- The admin overview no longer warns about an empty AI account address.

### Fixed

- An AI key that was revoked, has expired or belongs to another account no longer reads as "Connected": the dashboard card and the site page say "Needs a new key", and the builder shows the connect form again (#78). The refused key can still be replaced or disconnected. A slow or failing AI service does not change the state, and holds a page for 3 seconds at most.

## [3.0.0] - 2026-12-25

### Changed

- The plugin is now called **Sonik Builder** (before: Innovayse Sites, and "AI Sites" in the menu and on the dashboard). Its id stays `innovayse-sites`, so an installed copy updates in place and keeps its settings, sites and keys.
- New look: the icon, the cover and the screenshots carry the Sonik logo.
- **Breaking:** the AI spends the client's own credits. Each client connects their own AI account in the site builder with an API key created for the connection code shown there; the chat and its history use that client's key and nobody else's. The key is stored encrypted with the host's data protection, never sent back to a browser or logged, and shown by its first 12 characters and connection date; it can be replaced or disconnected.
- **Breaking:** the plugin is an `App` plugin, not a `Fulfilment` plugin. New routes `GET /ai-account`, `POST /ai-account` and `POST /ai-account/disconnect`; the dashboard card is `GET /dashboard` and shows the AI account's state and the sites.

### Added

- **Site admin**: a button beside Preview signs the owner in to the admin of their live site, where they edit its texts, images and lists, without a password. New route `POST /services/{serviceId}/site/admin-link`. A site last published before December 2026 has no such admin: publish it again first.
- The setting `aiAccountUrl` (https only, empty by default): where clients create keys and add credits. The admin overview warns while it is empty.

### Removed

- **Breaking:** selling AI credits in Hostpanel: the invoice, refund and lapse hooks, the settings `aiServiceKey`, `creditsAiKey`, `creditsProductIds`, `creditsSku`, `startCredits` and `orderUrl`, the routes `GET /credits` and `GET /services/{serviceId}/site/credits`, the credits tiles and the admin product table. Stored values of the removed settings are ignored.

### Upgrading

Do these **before** installing 3.0.0:

- **Retire the AI credits products and cancel or terminate their services.** Without this version's hooks nothing is granted for them, but Hostpanel keeps issuing renewal invoices for an active service until it is cancelled. Suspending, unsuspending or terminating such a service after the upgrade only changes its status in Hostpanel: a credits product has no hosting server or account, so no plugin or panel is called and nothing can fail or be damaged.
- **Settle refunds of credit invoices.** After the upgrade a refund is no longer capped by the unspent credits and no credits are taken back.
- Credits already granted in the AI service are no longer used by the plugin. An owner whose AI was paused there after a lapsed renewal may still be paused; check this in the AI service.

Then:

- Set `aiAccountUrl`, and make sure the package's `externalOrigins` holds that origin (`PREVIEW_ORIGINS` when the package is built), or the builder shows no link to it.
- Keep `ownerPrefix` as it is: client keys are issued for the owner reference it starts.
- Needs an AI service whose key routes accept a full owner reference (`{ownerPrefix}:{40 hex}`) as a key's scope.
- Tell clients to connect their AI account: until they do, the chat asks them to.

## [2.11.2] - 2026-12-25

### Fixed

- The builder on a hosting service that is not bound to an AI site no longer shows "No such site." twice and a create form that is always refused: it shows a note that the service has no site here, and the form appears only when the service has no site at all (#71).
- The chat no longer says "Order them:" followed by nothing when the credits order link is not configured: it asks the customer to contact support for credits. The admin overview warns when credit products are set but the order URL is missing (#72).

## [2.11.1] - 2026-12-19

### Fixed

- "Open the site builder" on the service's site page led to a 404: the builder path carried a `/client` segment the client portal does not have. It is now `/apps/innovayse-sites/services/{serviceId}/builder`.

## [2.11.0] - 2026-12-19

### Added

- "Resync" on the service's site page: after the service domain changes, makes the live and stage websites on the hosting account under the current names (`<domain>` and its companion), issues a new deploy key, points the site service at the new domain and preview domain, stores them on the site record and only then revokes the old key. `POST /services/{serviceId}/site/resync` (`PlaceNewOrders`, `strict` rate limit, client route, so the host grants the hosting access the call needs); answers "nothing to resync" when the stored names already match. The button asks for confirmation.

## [2.10.0] - 2026-12-17

### Changed

- The stage website is named with the SDK helper `PluginCompanionHostnames.For`: a service domain one label under a shared zone of the host (`intera.sites.example.net` under `sites.example.net`) gets the sibling `intera-stage.sites.example.net`, which the zone's wildcard DNS record and certificate cover. Every other domain, and every domain on a host that reports no shared zone, keeps `preview.<domain>`; sites already created keep the name stored for them.
- The manifest declares `"frameSubdomains": ["preview", "stage"]`. Built on Hostpanel.Sdk 3.22.0; `minHostVersion` is now 0.15.0 and `sdkPackageVersion` `3.22.0`.

## [2.9.0] - 2026-12-13

### Added

- "Redeploy live" on the builder: deploys the version that is live to the live site again (the same release, a fresh deploy job), so a change to the platform's deploy layer reaches a live site without a new version. Kit and application sites alike. `POST /services/{serviceId}/site/redeploy` (`PlaceNewOrders`, `strict` rate limit, the same owner check as publish) takes the `expectedVersion` the button showed (`redeployVersion` in the builder state) and refuses with a stale sentence unless it is still the live version, so it can never put another version live. The button asks for confirmation; the plugin logs the action and the site service stores the deployment with the reason `redeploy of the live release`. The rollback target stays on the release before the live one.

### Upgrading

- Needs the site service with redeploy through publish (innovayse-workspace !2803); an older one refuses a redeploy whose version has left the preview with the stale sentence.

## [2.8.1] - 2026-12-10

### Fixed

- The builder's private preview shows on hosts from 0.13.0 on: the manifest declares `"frameSubdomains": ["preview"]`, so the host adds `https://preview.<domain>` to the frame origins for the reader's own bound site domains, where the preview frame's link points (`/__preview/enter`). Before, only the bare and `www` names were allowed and the preview pane said "Nothing to preview yet". An older host ignores the member and behaves as before; `minHostVersion` stays 0.12.0 and the plugin stays on Hostpanel.Sdk 3.20.0 (the manifest test leaves the member out of its strict read, as it does the marketplace members).

## [2.8.0] - 2026-12-03

### Changed

- The Status tile of the admin "AI Sites overview" is coloured by the overview's `connected` field: "Connected" is a green badge and "Not connected" a red one, instead of a grey badge for both. The tile uses the stat block's `toneWhen` rules, read from the same overview reply, so the page makes no extra request.
- Built on Hostpanel.Sdk 3.20.0, which adds `toneWhen`, and records `sdkPackageVersion` `3.20.0`. `minHostVersion` stays 0.12.0, the host release that ships it.

### Added

- Select elements on the builder preview and let the AI change only those: text and images (innovayse/hostpanel#933). The builder's preview block has a second source, the private preview, framed from a fresh single-use link (`GET /services/{serviceId}/site/preview-frame`, `{ url }`, null when the preview cannot be opened), and declares `selection` on that source only, so the live site offers none; the chat sends it (`selection: true`). `POST /services/{serviceId}/site/selection` answers the chips (`{ items: [{ id, label }] }`), labelled from the site service's copy of the version on the preview, and the builder state names that release (`previewRelease`).
- A chat message may carry `selection: { releaseId, ids }`. It is page script output and is checked again on the server before anything changes: the exact shape, ids of the site service's form (at most 20, 128 characters), the release still on the preview (409 otherwise) and each id a field of the version behind it (400 otherwise). The plugin then sets the site service's edit scope (`PUT /api/v1/sites/{id}/edit-scope`) on that version, so a version that changes anything else fails its `scoped-edit` check and is never built; the result card says so. The model is told of the elements only from the site service's copy, JSON-encoded in a delimited block named as data, never text from the frame; the history keeps the customer's own message. A version the site's code has moved past is refused with its own sentence. A message without a selection first ends any scope an earlier one left (`DELETE .../edit-scope`); a failure there is logged and the message still goes, since a scope left behind only confines a turn more.
- The plugin tells the site service which origin may frame the private preview (innovayse/hostpanel#933). The new optional setting `clientPortalUrl` is the host's client portal address; its https origin (`https://host[:port]`, lowercase, path dropped, default port omitted) is sent with `PUT /api/v1/sites/{id}/preview-frame-origin` before the preview frame's link is issued, only when the site's `previewFrameOrigin` differs. An http address, or none, sends nothing. A failure answers a null frame address and is logged by code and status only.

### Upgrading

- Needs the site service with the version elements and the edit scope, and a Hostpanel build with preview selection (`selection` on the preview and chat blocks). The private preview is framed only where the preview's access cookie reaches a framed page; set `clientPortalUrl` to the client portal's https address, and run a site service with `preview-frame-origin` (innovayse-workspace !2294); without it the Preview source of the frame shows no page and selection is not offered there.

## [2.7.0] - 2026-12-03

### Added

- Restore of any earlier version (#43). The Versions tab has a form that puts the version of the number you name on the preview, whichever it is; the live site does not change, and Publish is the separate, confirmed step that follows. A version that is not built, a deployment already under way and an unknown number each get their own sentence.
- The admin panel of a service now shows the site of that service's client (#43). The host binds an admin call about a service to the service's client, so the panel reads the client's site and its latest versions, and has a "Roll back" action for support that puts the live site back to the version that was live before. It names the version live now as the one to undo, so a stale page cannot undo a newer publish, and it never restores the database. A call the host bound to no client, or to another service than the route names, answers not found. The notice that the host does not tell the plugin whose service it is, and the `unbound` status, are gone.

### Changed

- The setting `prodProductIds` is removed (#43). Which hosting products a site is built on is the operator's binding of the slot widgets in the host, and the plugin no longer keeps a second list. A service is one to build on when it already holds a site, or when the host grants hosting access for it (the host refuses that access for a service whose product is not bound). The dashboard card counts the sites of all of the client's services, and the admin overview no longer shows a hosting products tile or rows; it lists the AI credits products only.
- The two services' older word for the preview environment (the `liveStageRelease` member, the `PUBLISH_STAGE_NOT_VERIFIED_CONFLICT` code and the `deploy_stage` tool) is read in Infrastructure only and turned into the plugin's own names there.

### Upgrading

- Requires Hostpanel 0.12.0 or later, as 2.6.0 does.
- The `prodProductIds` setting is no longer read. A value still stored for it is ignored and can be left alone. Before upgrading, check on the Plugins page that the slot widgets of this plugin (the client service tab and the admin service panel) are bound to the hosting product(s) a site is built on: that binding now alone decides which services take a site.

## [2.6.0] - 2026-12-02

### Changed

- Built on Hostpanel.Sdk 3.19.0. `minHostVersion` is now 0.12.0, the host release that ships that SDK, and the manifest records `sdkPackageVersion` `3.19.0`, so a host that ships an older SDK refuses the install with a clear reason instead of failing to load the plugin. Nothing the plugin does changes with the SDK.

### Fixed

- The AI site tab on a client's service that holds no AI site, such as the hosting account a site's stage deploys to, no longer shows "No such site." twice (#39). The site status says the service has no AI site and to open the AI site tab of the service the site is built on, and the AI credits card shows the client's credits. Every other call on such a service, and any call on a service that is not the caller's, still answers not found.

### Upgrading

- Requires Hostpanel 0.12.0 or later.

## [2.5.0] - 2026-12-02

### Changed

- The admin "AI Sites overview" is readable at a glance. It opens with a sentence on what the page is for, then four short tiles (Status as "Connected" or "Not connected", Plugin version, Hosting products, AI credits packs) and a table of the bound products with what each is used for and the credits a new client gets ("120 credits" or "None"). When the plugin is not connected, a warning and the sentence saying what to fix appear under the title. The keys are part of the status, the service addresses and the build commit are no longer shown, and the version has no `+build` suffix. The table names each product by its name in the host's catalog (the column is "Product"), read in batches of at most 50 ids, and falls back to `#36` when the host does not offer its catalog or has no name for the id. The text keys `admin.keysConfigured` and `admin.productsSummary` are gone; the overview's reply now carries `status`, `connected`, `problem`, `version`, `hostingProducts`, `creditsPacks` and `products`.
- Built on Hostpanel.Sdk 3.18.0, which adds the optional host catalog API the overview reads product names from. `minHostVersion` is now 0.11.0, the lowest the SDK 3.18 manifest check accepts, so the plugin no longer installs on hosts older than 0.11.0. (Since 3.16.0:) Preparing an environment now hands the site service the PHP command line binary the host reports for the website's own PHP version, so the deployer runs artisan with the right PHP on any server, with no setting made by hand.

### Upgrading

- Requires Hostpanel 0.11.0 or later.

## [2.4.0] - 2026-11-25

### Added

- The Versions tab has a form to remove a version the site no longer needs. A version that is live, on the preview, kept for undo, the newest one or the base of the edit under way stays, and the reader is told why. The live site never changes.

## [2.3.2] - 2026-11-23

### Fixed

- Creating a site no longer fails with `InvalidRequest` when the host checks database labels. The two databases are now labelled `live` and `preview`, which the host's rule (a lowercase letter, then up to 14 lowercase letters or digits) accepts.

## [2.3.1] - 2026-11-23

### Fixed

- Creating a site no longer runs into the host's 30 second limit for a plugin call. A call now stops after 10 seconds, at the end of the step it is on (a single slow step can still run past that), and shows the site as being set up. Pressing Finish setup carries on from the recorded step and needs no body once the site exists. A deploy key left by an earlier attempt is revoked and cleared in one call, and the new key is issued in the next one, so a cut call can no longer leave a revoked key recorded or a new key unrecorded. Hostpanel.Sdk stays at 3.10.0.
- The log now says which upstream a call could not reach: the service and the kind of failure (for example `innovayse-ai (ConnectionError, ConnectionRefused)`), instead of only `UNREACHABLE 0`. It never holds an address, a path, a key or the failure message. A client page that failed while the AI service was restarting during a deploy shows up this way.

## [2.3.0] - 2026-11-23

### Added

- Optional secret setting `creditsAiKey`: an AI key generated in the AI service. When it is set, the chat and the reads of its conversations go to the AI service key routes (`POST /v1/key/sites/chat` and `GET /v1/key/sites/conversations/{id}`) with the key in the `X-AI-Key` header instead of the service key, so the credits of the key's organization pay for what the AI does. Every other call keeps the service key, and the site service never receives the AI key. When the setting is empty nothing changes. A key that cannot travel in a header (a space, a non-ASCII character, more than 512 characters) makes the setting invalid, reported by its name only; the key is never logged, echoed or stored.
- Clear sentences, in English, Russian and Armenian, for an AI key that is missing, invalid, revoked or expired (the error codes `AI_KEY_MISSING`, `AI_KEY_INVALID`, `AI_KEY_REVOKED` and `AI_KEY_EXPIRED`), shown in the chat where the administrator must add or replace the key in the plugin settings. A key whose organization is out of credits shows the existing "not enough AI credits" sentence.

### Fixed

- The state of a site no longer fails with a gateway error. The plugin asked the site service for the latest deployment of the preview environment by the name `Preview`, and the service only knows `stage` and `prod`, so it answered 400. The plugin now sends the same environment names it uses in every other call. Hostpanel.Sdk stays at 3.10.0.

### Upgrading

- Nothing to do: every stored setting keeps working, and without an AI key the plugin behaves as in 2.2.1.

## [2.2.1] - 2026-11-22

### Fixed

- The plugin runs on hosts with Hostpanel.Sdk 3.10 again. Version 2.2.0 was built on Hostpanel.Sdk 3.11.0, which released Hostpanel hosts (0.7.0 and later) do not ship yet, so the plugin could not be loaded there. It is built on Hostpanel.Sdk 3.10.0 as 2.1.0 was. The plugin uses nothing that 3.11.0 added, so its code and its settings are unchanged, and `minHostVersion` stays 0.7.0, the first host release that ships SDK 3.10.0.

### Upgrading

- Nothing to do: every stored setting keeps working. Install 2.2.1 instead of 2.2.0.

## [2.2.0] - 2026-11-21

### Changed

- The plugin is built on Hostpanel.Sdk 3.11.0. The release adds members for payment, registrar, provisioning panel and virtual server plugins and one host access kind for panel connections. The plugin uses none of them, so its code, its settings and `minHostVersion` (0.7.0) are unchanged.

### Upgrading

- Nothing to do: every stored setting keeps working.

## [2.1.0] - 2026-11-20

Clean-up of the plugin's internals, together with the optional setting `startCredits` that was already waiting for a release. No setting is removed.

### Changed

- The leftover "stage" vocabulary is gone from the plugin's own names now that the stage is the preview: `SiteEnvironment.Preview`, `RollbackPreviewAsync`, `LivePreviewRelease`, `UpstreamCodes.PublishPreviewNotVerified` and `AiToolNames.DeployPreview`. The strings the upstream services dictate (the `stage` path segment, `liveStageRelease`, `deploy_stage` and `PUBLISH_STAGE_NOT_VERIFIED_CONFLICT`) are unchanged and documented where they are written.
- The status line names a "site service" and an "AI service" instead of the services behind them, in English, Russian and Armenian. The text key `admin.products` of the sentences is now `admin.productsSummary`, so the sentences and the manifest locales no longer share a key.
- The note the AI credits cap puts on a refund is now a sentence of the plugin's text table (`refund.creditsUsed`, in English, Russian and Armenian) instead of an English string in the code. The host sends no language with a refund advice, so the note is written in English.
- Comments, documentation and the plugin's own messages call the services behind the plugin the site service and the AI service, instead of using their internal names. The plugin id and the setting keys are unchanged.
- The exception thrown for a fulfilment call without a client reference no longer talks about an old SDK version.
- The settings are read once for each plugin instance, and the adapters and routes are built once with them, instead of on every call.
- The connection check of the AI service no longer reads a credit balance for an invented owner. It looks up a purchase of a reserved owner that no client can have, which reads no balance and creates nothing.
- `Application/Endpoints` is split into `Routes`, `Chat`, `Hosting`, `Localization` and `Constants` folders, and the interface members of `Application/Interfaces` no longer repeat `public`.

### Added

- Optional setting `startCredits`: one-time AI credits per product, `productId:credits` pairs, comma-separated (e.g. `41:500`). A paid invoice (a $0 one included) with a line of such a product grants that many credits to the client's owner under the purchase key `{owner}-start-p{productId}`, recorded as package `isites.start-credits`. The key is the same on every invoice of that client and product and the AI service grants a key once, so renewals and replays add nothing; a client gets a product's start credits once. The admin summary shows the setting.
- Tests that every sentence is written in en, ru and hy with the same placeholders, that every text key constant names a sentence, that the sentences and the manifest locales share no key, and that the settings are read once per plugin instance.

### Upgrading

- Nothing to do: every stored setting keeps working.

## [2.0.0] - 2026-11-20

The new sites design: the preview and the live site both run in the client's own hosting account, and the preview opens in a new tab. This release breaks the 1.x set-up (see "Upgrading").

### Changed

- The live site and its private preview are two websites of one hosting account, each with its own database. The host creates them for the plugin (`IPluginHostHostingApi`: `EnsureWebsiteAsync`, `EnsureDatabaseAsync`) and the site service sets each environment up with the database (`POST /api/v1/sites/{id}/{stage|prod}/prepare`). The live website is the service's domain with the document root `sites/live/current/public`, the preview is `preview.<domain>` with `sites/preview/current/public`; both document roots may be links, and the PHP version is the highest the account offers that is 8.3 or newer.
- Creating a site is resumable, with recorded states `Targeted`, `WebsitesReady`, `LivePrepared` and `Ready`. One SSH deploy key is issued, for the live account only, and the target is set with `PUT /api/v1/sites/{id}/targets/prod` and the preview domain. A failed or cut-off call is finished by the next one from where it stopped. A database whose password was lost (the host returns it once) is removed and made again, a database whose preparing failed is removed, and the password lives in memory only. The old two-call flow with a stage account is gone; the create call answers the finished site, or a problem.
- What the account can do is checked before any step has a side effect (`GetHostingCapabilitiesAsync`): a host without hosting access, or an account without SSH, websites or databases, or without PHP 8.3 or newer, answers one sentence and issues no SSH key. One mapper turns every refusal of the host into its sentence; the reasons `InvalidRequest` and `Conflict` have their own sentences.
- The builder's frame shows the live site only. Preview is an action in the header that asks `POST /services/{serviceId}/site/preview-link` for a link and opens it in a new tab (`openUrlFrom: "url"`); it shows while `canPreview` of the builder state is true. The route answers `{ "url", "expiresAt" }`, only for a link whose host is the site's own preview domain, and never logs the link.
- The manifest asks for `hostAccess` `ssh`, `websites` and `databases` and requires Hostpanel 0.7.0 or later (`minHostVersion`). The texts, in en, ru and hy, speak of the preview instead of a stage. The plugin is built on `Hostpanel.Sdk` 3.10.0.
- The site route no longer answers `stageUrl`; `liveStage` is now `livePreview`. A version shown as on the preview reads "On preview".

### Removed

- The stage product: the setting `stageProductIds`, the stage account of a site, the stage claims in the plugin store, the stage address and the two-call creation. Remove the AI Hosting stage product from the storefront.
- Element selection on the builder preview (innovayse/hostpanel-sites#933): the preview selection, `POST /services/{serviceId}/site/selection`, the selection body of a chat message, the edit scope calls to the site service and the scoped-edit reason of a failed check.

### Upgrading

- Needs the site service with the preview domain, the prepare route and the preview link, and a host with hosting access and `openUrlFrom`. Deploy those first.
- A site created by 1.x keeps working. A creation that 1.x left half done (`StageBound`) reads as `Creating` and starts over; the SSH key it issued on the stage account is not known to the plugin any more and stays for the client to remove in the hosting panel.

## [1.2.0] - 2026-11-14

### Fixed

- An AI answer no longer goes missing when the builder page is reloaded during a turn. The plugin now remembers a turn the AI took until its stream keeps the answer (`turn:{serviceId}` in the plugin store). While such a turn is pending, the chat history (`GET …/site/chat`) and the new `GET …/site/chat/status` read the conversation from the AI service (`GET /internal/sites/conversations/{id}`, the AI service MR !1151): while it still runs, the history ends with a "still working" line that is not kept and the builder shows a notice with a "Check again" button that re-reads the chat every few seconds until the turn has ended; once it has ended, its last answer (with the failure sentence when it was cut short, and the result card of a new version) is kept once. A stream that finished normally keeps the answer as before and the history does not ask the AI service. An the AI service without the route (404 or 405) leaves the history as it was.

## [1.1.0] - 2026-11-14

### Fixed

- Creating a site no longer leaves SSH keys on the hosting servers that nothing revokes, and no longer times out on a slow SSH agent (#391). Each issued deploy key is recorded in the plugin store before it is used, so a key whose binding and revoke both failed (a slow agent, a call the host cancelled at its 30 second limit) is revoked by the next attempt; before, only a key whose binding had succeeded was remembered. Creating now takes two client calls, one target each: the form's call creates the site and binds the stage account and answers 202 with `setupPending: true` (site status `settingUp`), and a "Finish setup" action in the builder binds the live account. A failed live binding keeps the stage binding; the retry binds the live account only. The plugin SDK has no background mechanism, and the host API that issues keys works only inside a client call, so the binding cannot run in the background.
- The builder preview shows a new version as soon as it is on the preview, and the live site right after a publish, without a manual reload (#390). The `stageUrl` and `prodUrl` of the site route now name the release live on each target as `?release=<id>`, so a new deploy is a new address: the preview frame loads it afresh instead of showing the page the browser cached for the same address. A target with no release live keeps its plain address.

## [1.0.1] - not released (included in 1.1.0)

### Added

- Marketplace listing: two screenshots (a branded hero with the plugin icon and a site builder view) in `package/screenshots/`, shipped in the package next to the cover. The editable sources are in `design/`. Only generic example data is shown.
- The manifest is complete for the marketplace: `minHostVersion` 0.5.0 (the host range), `permissions` (an empty list: the plugin needs no process, raw socket, reflection emit, native or file system access), `license` (Proprietary), `documentationUrl` and `supportUrl`. `ReleaseMetadataTests` pins these members.
- `CHANGELOG.md` is shipped inside the signed package, so the marketplace reads the release notes of each version from its `## [x.y.z]` section. The release workflow stops when the tagged version has no such section of at least 10 characters, and `ReleaseMetadataTests` checks the same in the tests.

### Changed

- The plugin icon is now the real Innovayse AI mark from the brand set (the Innovayse AI tile, copied unchanged), and the fallback colour in `plugin.json` is the brand blue `#2563eb`. The cover and both screenshots show that mark and the brand colours, rendered at 1600 by 1000, and `PluginListingTests` pins that size. The manifest test now expects the mark's 32 by 32 viewBox and allows a gradient defined in the same document.

### Fixed

- A stored site state is read by one exact member name only. A comma separated list, a number in a string, or surrounding spaces no longer read as a combination of states; the record is treated as missing, as before for any unknown word. `SiteStateJsonConverterTests` covers them.

## [1.0.0] - 2026-11-08

First public release. The plugin is free; site generation uses the Innovayse AI service, which is billed separately by its own plan.

### Added

- Marketplace listing: `tags` in `plugin.json` (websites, hosting, builder) and a cover image. The cover is `screenshots/sites-cover.webp`, which the package carries in its `screenshots` folder so the marketplace shows it; its editable source is `design/sites-cover.svg`. The package check and the release staging now include it, and `PluginListingTests` pins the tags and the image.
- The release workflow uploads the signed package to the plugin marketplace after the GitHub release, as a Free plugin under the official publisher. It needs the `HOSTPANEL_PLUGINS_API_KEY` environment secret and the `HOSTPANEL_PLUGINS_API_URL` variable (organization or repository level, an `innovayse.com` https origin with no path, port or user info) and refuses to run without them. A re-run reuses the existing release and uploads its signed zip, treats an already published version as success only when the sha256 matches, and a manual run with a tag input retries just the upload.
- Select elements on the builder preview and ask the AI to change only those: text and images. Needs a Hostpanel build that includes innovayse/hostpanel#946 (preview selection) and the sites service's edit scope. Deploy in this order: the sites service, then Hostpanel, then this plugin. A plain chat message clears any edit scope left behind; if that call fails it is logged and the message still goes.

### Changed

- `PREVIEW_ORIGINS` is optional in `scripts/package.sh`, `scripts/build-package.sh` and the release workflow. Left empty, the signed manifest keeps an empty `externalOrigins` list and the package works on every Hostpanel install, because the live and the stage site are the customer's own hosting services and Hostpanel opens links and previews on the reader's own service domains. Bind the slot widgets to the live and stage hosting products; this needs a Hostpanel version that accepts service domains for plugin links. When set, the origins keep the https-only check.
- A new plugin icon: a white site window with a spark on a teal tile, in the rounded tile style of the Innovayse marks. It is a plain SVG with a 24 by 24 viewBox, well under the icon size limit, and the manifest tests pin the viewBox.

### Fixed

- A result card's Publish and Undo are offered only while they still apply: Publish while the card's version is the one to publish, Undo while it is on the preview, so an old card no longer shows "Publish version N" after that version is live or a newer one has replaced it. The state route answers the new `previewVersion`. Needs a host that reads `visibleWhen` on a card's actions (hostpanel #982); a host without it keeps showing the buttons, and the routes still refuse a stale call. Deploy the host first.
- Publish and undo send the version the customer saw and are refused, with a sentence and a refreshed page, once the preview has moved; a result card's Publish names its version. Needs a host with `bodySource` on action blocks (hostpanel #940) and, for undo, `expectedVersion` on the stage rollback of the site service: deploy both first.
- The builder's live and preview versions and Publish find a version by its release instead of among the newest 100, so an older live version is still named and can still be published. Needs the `versions/by-release` route of the site service: deploy that first.

### Changed

- The client UI is a builder workspace (`views/builder.json`, a `workspace` page): chat, versions and domain beside a sandboxed preview of the stage and live site; the create form shows only while no site exists; publish shows its result without a reload. The service tab opens it. Built on `Hostpanel.Sdk` 3.2.0.
- The builder's top is one slim line (site, domain, live version, credits, publish with its version number), new conversation is a small action on the tab row, versions are cards with a check summary, the preview carries a note saying which version it shows, and the empty chat offers three ready-made messages.
- A result card says what changed and what the turn charged, both from the service's own data; a failed one offers Try again and details of its checks.
- A chat turn shows its tool work as steps and closes with a card read from the version's real state: ready to review with Publish and Undo, or not applied with the reason. New routes `GET .../site/state` and `POST .../site/undo`.
- Built on `Hostpanel.Sdk` 3.0.0 (the package was `Innovayse.SDK` 2.1.0-preview.2): the package pin, the usings and the docs follow the rename. The pin is one exact version in `Directory.Packages.props`. A plugin built on this does not load on a host that ships SDK 2.x.
- The code is laid out in the `Domain`, `Application` and `Infrastructure` layers, with the two upstream clients behind the `ISitesApi` and `IAiSitesApi` ports and the settings reader in Infrastructure. The entry point is now `Innovayse.Hostpanel.Plugins.Sites.Application.SitesPlugin`; the plugin id `innovayse-sites` is unchanged. A `LayerDependencyTests` architecture test pins the layers.
- `ChatRequest` is `ChatInstruction`.
- Merged the plugin fixes of the upstream repository onto this layout: the plugin is listed on the Integrations page (`showInIntegrations`), chat send and reset need `PlaceNewOrders`, replies are typed view records, the stored site state is read by name or by its old number, version statuses are shown in the reader's language, a failed key revoke is bounded and logged, every upstream read is size and time bounded, and the test run has a hang timeout. The project, namespace and assembly stay `Innovayse.Hostpanel.Plugins.Sites`, the plugin namespace the host carves out.
- The release workflow signs with the pinned Hostpanel signing tool in the protected `release` environment (the signing key and its id are environment secrets); the package job stages the folder with `scripts/package.sh` and the `PREVIEW_ORIGINS` repository variable. Dependabot is removed.

### Added

- A plugin icon (`icon.svg`, named by `icon` in the manifest) with a test that it is a plain SVG.
- `rules/`, `CONTRIBUTING.md`, `.editorconfig` and the company, author and copyright metadata.
- A commented local source line in `nuget.config` for development against an unreleased SDK build.
