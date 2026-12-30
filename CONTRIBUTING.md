# Contributing to Brine2D

Brine2D is a maintainer-led project with a deliberate design, built in spare time. The best ways to help are to build things with it, report bugs and test on macOS and Linux. Changes to the engine itself are rarely accepted, so please open an issue before writing any code.

## Ways to help

- **Build something.** Games, demos, tools and packages built on Brine2D are very welcome. Share them in [Discussions](https://github.com/CrazyPickleStudios/Brine2D/discussions).
- **Publish packages.** The public interfaces and DI setup are there so you can extend the engine without needing anything merged. Dialogue systems, inventories and extra components all fit.
- **Report bugs and share ideas.** Both are welcome. Ideas come with no promise that they'll be adopted.
- **Fork it.** If you want the engine to go in a different direction, Brine2D is MIT licensed and you're free to take it there.

## Reporting problems

Open an issue at [github.com/CrazyPickleStudios/Brine2D/issues](https://github.com/CrazyPickleStudios/Brine2D/issues) with:

- The Brine2D version, .NET SDK version and operating system
- What you expected and what happened
- The smallest code that reproduces it, and the log output if there is any

Questions and ideas are better suited to [Discussions](https://github.com/CrazyPickleStudios/Brine2D/discussions).

## Building and testing

You need the .NET 10 SDK. SDL3 and its companion libraries come from NuGet. On Linux and macOS, text shaping also needs the system HarfBuzz and FreeType libraries (see the README).

~~~bash
dotnet build
dotnet test
~~~

CI builds and tests in Release on Windows, macOS and Linux, so run `dotnet test -c Release` before opening a pull request if you can.

## Pull requests

Small, well-scoped fixes are welcome. For anything larger, please open an issue first so you don't spend time on a change that doesn't fit the engine's direction. A pull request that doesn't fit may be declined, and that is not a judgment on the work.

- Branch from `main` and keep each pull request to one change.
- Add or update tests for anything you add, change or fix. The unit tests live in `tests/Brine2D.Tests`.
- Match the surrounding code. Files follow the ReSharper and StyleCop layout, with comments only where the code needs explaining.
- New members on public interfaces such as `IInputContext` should be default interface members so existing implementations keep compiling.
- Update `CHANGELOG.md` under the top section for any change a user would notice, and mention breaking changes explicitly.
- Make sure the build has no new warnings and every test passes.

## Platform testing

macOS and Linux build and test cleanly in CI, but runtime testing there is limited. Running the samples on those platforms and reporting what you find is one of the most useful things you can do.

## License

By contributing you agree that your work is released under the [MIT License](LICENSE).
