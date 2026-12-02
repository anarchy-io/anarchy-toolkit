# {{ProjectName}}

The code more than one test kind (unit, integration, end-to-end) can use: fixtures, mocks, fakes, helpers and
custom assertions. Every test project references it.

It is not a test project and runs nothing by itself: it builds on top of Anarchy's `Anarchy.Toolkit.Testing*`
packages, which it references for the test projects, so that shared code can use their test cases, fixtures
and helpers.

Keep code that only one test kind uses in that test project.

See [Testing](https://anarchy-io.github.io/anarchy-toolkit/conventions/testing.html).
