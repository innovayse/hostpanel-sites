# Plugin rules

This repository is one Hostpanel plugin (`innovayse-sites`, an app plugin with the `endpoints` capability), built as an independent package against the published SDK.

## Contract

- The plugin compiles only against the published `Hostpanel.Sdk` NuGet package, pinned to one exact version in `Directory.Packages.props`. No project reference, no submodule, no private feed. A new SDK version is a deliberate change of that one line, made by hand together with the code that adopts it; no bot opens dependency pull requests here.
- `nuget.config` lists nuget.org as the only active source; a commented `local` line is the only other thing it may carry, for trying an unreleased SDK build, and is never committed enabled.
- `package/plugin.json` is manifest version 2: `id` (`innovayse-sites`, never changes), `name`, `version`, `author` (Innovayse), `description`, `type`, `icon`, `entryPoint`, `sdkVersion`, typed `settings`, `locales` for en, ru and hy, the declared `api` routes and the `ui` pages and slots. The `entryPoint` is the full name of the class in `Application/` that the host builds. The `version` is the placeholder `0.0.0`; the release script writes the tag's version, and the site origins the preview links may open, into the staged copy.
- The host builds the plugin from its configuration through the plugin constructor. Settings arrive as `integration:innovayse-sites:<key>`. The plugin never reads files, environment variables or another configuration source.
- Routes are the ones `api` declares and nothing else; the plugin answers them through `IPluginEndpoints`. Which hosting products a slot widget shows on is the operator's binding in the host, never the manifest's and never a plugin setting.
- The plugin never references a host assembly. A package must not carry an assembly the host already provides (the SDK, `System.*`, `Microsoft.*`, or anything named like a host assembly): the host refuses it, and a second copy of the SDK would give the process two different plugin contracts.

## Layers

```text
src/Innovayse.Hostpanel.Plugins.Sites/
  Domain/            pure rules and values: owner references, the panel key, the panel's shapes, site shapes, upstream endpoint, exception, error codes and limits, the site state and its stored form
    Enums/
  Application/       the entry point (SitesPlugin), the runtime it composes once per instance (SitesRuntime), the routes, the settings, and the ports
    Endpoints/       what the routes share: the call context, the records kept in the plugin store, the checks on versions
      Panel/         the owner's connected AI account (stored encrypted, plugin-wide), the selling settings, the clients' credits and the names they are known by
    Fulfilment/      paid and refunded credit packs
      Routes/        the client and admin routes, one class per area
      Chat/          the chat turn: mapping upstream events, the pending turn, the result of a turn
      Hosting/       creating a site in the hosting account: the checks, the layout, the PHP version
      Localization/  the sentences in en, ru and hy and their keys
      Constants/     the names of routes, events, tools, codes and fields the routes read
      Views/         what a route answers, one record per shape
      Extensions/    mapping upstream shapes to views
    Interfaces/      ISitesApi, IAiSitesApi, IPanelApi, IPanelSecretProtector
    Settings/        the typed settings
    Upstream/        the shapes of a chat turn that the port exchanges
  Infrastructure/    the HTTP clients implementing the ports, server-sent events, reading the configuration, encrypting keys
    Configuration/
    Security/        the host's data protection behind IPanelSecretProtector
    Upstream/        the clients, their wire bodies and the bounded stream reader
      Extensions/
```

- Dependencies point inward only: Infrastructure uses Application and Domain, Application uses Domain, Domain uses neither.
- Domain has no HTTP, no configuration and no host contract.
- The entry point is the one Application type that names an Infrastructure type, to compose the adapters and read the configuration, once for each plugin instance. The architecture test pins this.
- Every call to the site service and the AI service goes through a port.

## Secrets and errors

- A key is never logged, never put in an exception message, never returned to the host and never present in a fixture that could work. The owner's panel key of the AI service and the device code of a connection are stored only encrypted with the host's ASP.NET data protection and never returned to a browser; a chat call uses the panel key for the owner reference of the client the host names, never one a request names. A client is never told of the owner's balance or key. The deploy key of a hosting account is sent once to the site service and kept nowhere by the plugin.
- An exception from an upstream service carries a service name, a status and a machine readable code only, not the service's text or the request body.
- Failures on our side of the HTTP call are reported as the plugin's own `UpstreamException`, so the routes only have one thing to catch.
- A reply to a client never carries an owner reference, a site id of another client, an account user or an internal address.

## The package

A package is a folder with the plugin assembly, `plugin.json`, its `views/`, `icon.svg` (the icon `plugin.json` names, a plain SVG with no script, no event handler and no external reference) and `LICENSE`. `scripts/package.sh <version> <assembly-dir> <folder>` stages it from a Release build and refuses a missing icon, a second assembly and a non-https `PREVIEW_ORIGINS` entry (the variable itself is optional). Never copy the whole build output.

## Signing

- An uploaded package carries a detached Ed25519 signature, `plugin.sig` at its root. The host checks it before any assembly of the plugin is loaded. An unsigned package, a malformed signature, an unknown key id and a changed file are each refused with their own error.
- The signature covers a text made of a version header, the key id and one line per file with its SHA-256 and path. The release workflow produces it with the signing tool of the Hostpanel repository, so the format is the code the host verifies with. `scripts/sign-package.sh` writes the same format for a local build.
- Operators trust a key by adding its id and public key under `PluginSigning:OperatorKeys`. Release notes carry the key id and the public key.
- The private key lives only in the protected `release` environment of this repository as the secret `PLUGIN_SIGNING_KEY`, with its id in `PLUGIN_SIGNING_KEY_ID`. It is never committed, never written inside a git working tree, and removed from the runner as soon as the signature exists. Only the sign step of `release.yml` sees it.
- The signing tool comes from the Hostpanel repository at the commit named by the repository variable `HOSTPANEL_SIGNER_REF`, checked to be a full 40 character SHA before anything is fetched. It is a variable with no default, so a release never signs with a tool nobody pinned. Moving it is a reviewed change of that variable.

## Release

1. Merge to `main` with a `CHANGELOG.md` section headed `## [X.Y.Z]` for the version, at least 10 characters of notes: the file ships inside the package, the marketplace shows that section as the release notes, and the release stops without it.
   Rewrite `changelog` in `package/plugin.json` for the same version: the host shows that member, not the file, as the release notes.
2. Push the tag `v<MAJOR.MINOR.PATCH>` on a commit that is on `main`; the workflow refuses any other.
3. `release.yml` builds, tests, stages the package with the tag's version and the optional `PREVIEW_ORIGINS` repository variable, signs it in the `release` environment and attaches the signed zip and its checksum to a GitHub release.
