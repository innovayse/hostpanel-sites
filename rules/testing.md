# Testing

Tests come with the code, in the same change.

## One test project

`tests/Innovayse.Hostpanel.Plugins.Sites.Tests` uses xUnit and FluentAssertions. Its folders mirror the source layers:

| Folder | What it covers |
|---|---|
| `Domain/` | owner references, AI keys and the other pure rules |
| `Application/` | the routes, against the real Infrastructure code and a scripted upstream |
| `Infrastructure/` | the HTTP clients and the settings reader, against an in-process handler |
| `Architecture/` | the layer rule, below |
| `Security/` | no key, owner reference or internal address reaches a reply, a store or a log; input limits |
| `Fixtures/` | the stand-ins and helpers, documented like any other code |

`PackageManifestTests` and `PackageSignatureTests` stay at the root of the test project.

## No network, no host, no mocks of our own code

- The upstream services are replaced by an in-process HTTP handler. A test never calls a real service and never needs a real key.
- Do not mock our own types. Use the real class with a fake for the outside edge (the HTTP transport, the host API and store, the clock).
- Fixtures contain invented names and keys that cannot work anywhere.

## Tests every change keeps green

- The manifest tests: `plugin.json` parses, its entry point is the plugin class, its routes equal the ones the plugin dispatches, every label exists in the three languages, its icon is a plain SVG that ships in the package, and the plugin is built against SDK 3.
- The behaviour tests: routes, connecting the owner's AI account, selling and delivering credits, failure paths, and that a secret never appears in a reply, a store or a log.
- The architecture test (`Architecture/LayerDependencyTests`): Domain references neither Application nor Infrastructure; Application references no Infrastructure type except in the entry point, which composes the adapters; every type lives in a layer.
- `scripts/tests/build-package-origins-test.sh` checks that the package script refuses origins the host could never match, accepts an empty list, and stages the manifest for both cases.

## Running

Needs the .NET 9 SDK only; `scripts/test.sh` runs the same in a throwaway container.

```bash
dotnet test
```

CI runs the same command with warnings as errors.
