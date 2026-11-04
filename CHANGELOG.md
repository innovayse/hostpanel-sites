# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Built on `Hostpanel.Sdk` 3.0.0 (the package was `Innovayse.SDK` 2.1.0-preview.2): the package pin, the usings and the docs follow the rename. The pin is one exact version in `Directory.Packages.props`. A plugin built on this does not load on a host that ships SDK 2.x.
- The code is laid out in the `Domain`, `Application` and `Infrastructure` layers, with the two upstream clients behind the `ISitesApi` and `IAiSitesApi` ports and the settings reader in Infrastructure. The entry point is now `Innovayse.Hostpanel.Plugins.Sites.Application.SitesPlugin`; the plugin id `innovayse-sites` is unchanged. A `LayerDependencyTests` architecture test pins the layers.
- `ChatRequest` is `ChatInstruction`.
- Merged the plugin fixes of the upstream repository onto this layout: the plugin is listed on the Integrations page (`showInIntegrations`), chat send and reset need `PlaceNewOrders`, replies are typed view records, the stored site state is read by name or by its old number, version statuses are shown in the reader's language, a failed key revoke is bounded and logged, every upstream read is size and time bounded, and the test run has a hang timeout. The project, namespace and assembly stay `Innovayse.Hostpanel.Plugins.Sites`, the plugin namespace the host carves out.
- The release workflow signs with the pinned Hostpanel signing tool in the protected `release` environment (the signing key and its id are environment secrets); the package job stages the folder with `scripts/package.sh` and the `PREVIEW_ORIGINS` repository variable. Dependabot is removed.

### Added

- A plugin icon (`icon.svg`, named by `icon` in the manifest) with a test that it is a plain SVG.
- `rules/`, `CONTRIBUTING.md`, `.editorconfig` and the company, author and copyright metadata.
- A commented local source line in `nuget.config` for development against an unreleased SDK build.
