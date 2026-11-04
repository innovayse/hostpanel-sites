# Naming

- C# is PascalCase for types, members and namespaces; `_camelCase` for private fields; camelCase for parameters and locals.
- The project, namespace and assembly are `Innovayse.Hostpanel.Plugins.Sites`; the test project is `Innovayse.Hostpanel.Plugins.Sites.Tests`. Folder equals namespace. The host reserves the assembly prefix `Innovayse.Hostpanel.` for its own assemblies and carves out `Innovayse.Hostpanel.Plugins.<Name>` for plugins, so no other name under `Innovayse.Hostpanel.` may be used.
- Layer folders are `Domain`, `Application` and `Infrastructure`. Enums live in an `Enums/` folder of their layer. Ports live in `Application/Interfaces/` and are named `I<Thing>`.
- A generic `Name<T>` lives in `NameOfT.cs`.
- No `*Request` or `*Response` type names. Name the thing it is: an instruction, an outcome, a status, a turn.
- Shapes an upstream service dictates keep the service's field names, written only in Infrastructure or in the Domain records the clients read them into.
- `package/plugin.json`: `id` is lower case and never changes after release; setting keys keep the spelling installed plugins already store their values under; locale keys are `<area>.<name>` and exist in en, ru and hy.
- The tag of a release is `v<major>.<minor>.<patch>`; the staged manifest gets the same version.
- Tests are named `<Type>Tests`, methods `<Member>_<Condition>_<Result>` or a short sentence that states the behaviour.
- The plugin names no other product, company, server or internal system outside what it integrates with by design, and no external product name in code, comments, fixtures or documentation.
