# GitHub package publishing

The Anarchy Toolkit's [package publishing workflow](https://github.com/anarchy-io/anarchy-toolkit/blob/main/.github/workflows/cd-publish-packages.yml) publishes NuGet versions already committed to `main`. It runs on pushes to `main` and supports manual retries. Prepare version bumps and release notes in a reviewed pull request using the [contribution release process](https://github.com/anarchy-io/anarchy-toolkit/blob/main/.github/CONTRIBUTING.md#publishing-packages-maintainers).

## Configure trusted publishing

1. Configure NuGet trusted publishing for this repository and the `cd-publish-packages.yml` workflow, giving it access to the intended NuGet package IDs.
2. Set the repository Actions secret `NUGET_USER` to the NuGet identity configured for trusted publishing.
3. Protect `main` with required pull requests, reviews and passing checks. Protect changes to the workflow, block force pushes and restrict branch deletion.

The publishing job requests `contents: read` for checkout and `id-token: write` to obtain a temporary NuGet API key via OIDC. Checkout does not persist credentials. The workflow has no repository write step or GitHub App and does not invoke an Actions environment approval gate. Required reviews and checks on `main` are configured in GitHub branch protection or rulesets.

## Retry a publication

In **Actions**, open **[Continuous Delivery] Publish Upgraded Packages**, choose **Run workflow** with `main` selected, and start it. Both push and manual runs check out the current `main`; there are no version or release-commit inputs.

The `publish-nuget` concurrency group allows one active run and does not cancel it. GitHub may replace an older pending run with a newer one. Publishing is not transactional: if a run has already pushed some packages before failing, resolve the cause and retry. The workflow publishes in dependency order and skips versions already present on NuGet.
