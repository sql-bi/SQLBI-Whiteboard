# Development and release

How the project is built, packaged, and shipped. The reasoning behind these choices is in
[decisions.md](decisions.md). Everything described here is built and in use.

## What to run

Day-to-day shipping is a merge, plus one of the GitHub Actions below when the merge is not
enough (a retry, or a deploy that has no new commit). Pull request validation runs by
itself. Do not run it to “release” anything.

| You want to | Do this |
| --- | --- |
| Land a change | Open a pull request against `main`. The **Pull request** Action builds and tests; merge when it is green. |
| Ship a Whiteboard pre-release | Merge to `main` (anything except `docs/`, `site/`, `vscode/`, `CHANGELOG.md`, and top-level markdown). Azure Pipelines **SQLBI Whiteboard** signs and publishes the GitHub prerelease. To rebuild an existing commit: Azure DevOps → that pipeline → **Run pipeline**. Do not use **Re-run**. |
| Say what a release gives people | Add a `## <version> - <date>` section to `CHANGELOG.md`, in the same pull request that bumps `VersionPrefix`. The **Release notes** check fails without it. That one file becomes both the GitHub release body and the [What's new](https://whiteboard.sqlbi.com/changelog.html) page. |
| Promote that build to a full release | Approve the **Release** stage of the same Azure run. Nothing is rebuilt. |
| Ship a VS Code extension update | Bump `version` in `vscode/sqlbi-whiteboard/package.json` in a pull request and merge. The **Publish VS Code extension** Action publishes `sqlbi.sqlbi-whiteboard` if that version is not already on the Marketplace. To retry: Actions → **Publish VS Code extension** → **Run workflow**. |
| Update whiteboard.sqlbi.com | Merge a change under `site/`. The **Publish site** Action deploys, writing the landing page in every language of `site/i18n` on the way. To retry: Actions → **Publish site** → **Run workflow**. |
| Rebuild brand assets | Run `scripts/build-assets.ps1` locally. Only when the artwork changes. |
| Build a Store MSIX | `scripts/build-installer.ps1` already writes `SQLBI.Whiteboard.<version>.x64.msix`. To pack only: `scripts/build-msix.ps1`. Identity version is `VersionPrefix.0`. |
| Submit to the Store | Nothing. Approving the **Release** stage also runs the **Store** stage, which submits that run's MSIX. To skip it for one run, clear **Submit the released MSIX to the Microsoft Store** in **Run pipeline**. Listing text is still by hand: `installer/msix/STORE-LISTING.md`. |

The three GitHub Actions live under **Actions** in this repository. Their names are
**Pull request**, **Publish VS Code extension**, and **Publish site**. The signed
Whiteboard pipeline is not a GitHub Action; it stays in Azure DevOps because of the
certificate (decision 3).

Version numbers are reviewed in pull requests, not typed into a pipeline UI.
Whiteboard's version is `VersionPrefix` in `Directory.Build.props`. The VS Code
extension's version is `version` in `vscode/sqlbi-whiteboard/package.json`. They move
independently.

---

## Day to day

`main` is protected. Work on short-lived branches and merge through a pull request — the
workflow is in [CONTRIBUTING.md](../CONTRIBUTING.md), and the reasoning is decision 11.

Everything builds with the .NET 10 SDK on Windows:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\run.ps1
```

Core-only verification needs no WPF:

```powershell
dotnet run --project .\tests\SQLBI.Whiteboard.Core.SmokeTests\SQLBI.Whiteboard.Core.SmokeTests.csproj
```

`TreatWarningsAsErrors` is on for every project. A warning fails the build.

## Channels

Two download channels, and they are separate products so both can be installed at once.

| | Released | Pre-release |
| --- | --- | --- |
| Product name | SQLBI Whiteboard | SQLBI Whiteboard (Dev) |
| Install folder | `…\SQLBI\Whiteboard` | `…\SQLBI\Whiteboard Dev` |
| Settings | `%APPDATA%\SQLBI\Whiteboard` | `%APPDATA%\SQLBI\Whiteboard Dev` |
| Registers `.wboard` and `.wimport` | yes | no |
| Marker file | none | `channel.txt` beside the executable |
| Published as | GitHub Release | GitHub prerelease |

The application reads `channel.txt` at startup (`AppChannel`). Its absence means the
released channel. Binaries are identical across channels.

## Building installers locally

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-installer.ps1 -Version 1.0.0
```

Produces, under `artifacts/installer`, four MSIs (released and pre-release, each per-machine
and per-user) and a portable ZIP. Signing is not performed locally.

The WiX toolset is pinned in `.config/dotnet-tools.json`; the script restores it and adds
the required extensions on every run, because extensions are per-machine state that a fresh
build agent does not have.

## Regenerating brand assets

Only needed when the artwork changes. The master is
`src/SQLBI.Whiteboard/Assets/SQLBI.Whiteboard.svg`; everything else is generated and must
not be hand-edited.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-assets.ps1
```

Colors live in two places that must be changed together: the SVG, and
`tools/AssetGenerator/Program.cs`.

---

## How it works

### GitHub Actions

Three workflows in `.github/workflows/`. None of them see the EV certificate. Logs are
public, so they must not print tokens.

**Pull request** (`.github/workflows/pull-request.yml`) runs on every pull request against
`main`, and can be started by hand if a check needs repeating:

- **Build and test** — restores, builds the solution in Release, and runs the Core smoke
  tests. A warning fails it.
- **Build installers** — runs `scripts/build-installer.ps1` unsigned, so WiX authoring
  errors surface here rather than at release time. The output is discarded. It builds a
  diagonal pair of variants, framework-dependent, which is enough to walk every `<?if?>` in
  the WiX source.
- **VS Code extension** — compiles and tests `vscode/sqlbi-whiteboard` when that tree
  changed.

Fork pull requests get the same jobs and no secrets.

**Publish VS Code extension** (`.github/workflows/publish-vscode-extension.yml`) publishes
`vscode/sqlbi-whiteboard` as `sqlbi.sqlbi-whiteboard`. It runs when that extension's
`package.json` lands on `main`, and on **Run workflow**. It packages, then publishes only
when `version` is not already on the Marketplace, so a description-only edit does not
republish. It does not rewrite the version.

The repository secret `VSCE_PAT` is a Marketplace **Manage** personal access token with
organization **All accessible organizations**. Create it in the Azure DevOps organization
tied to the `sqlbi` publisher, then add it under the GitHub repo **Settings → Secrets and
variables → Actions**. Forks never receive it.

**Publish site** (`.github/workflows/publish-site.yml`) deploys `site/` to GitHub Pages
when that tree changes on `main`, when a release is published, and on **Run workflow**.
`site/CNAME` carries the custom domain.

### Release notes

`CHANGELOG.md` is the only place release notes are written, and `scripts/release-notes.ps1`
is the only thing that reads it. One `## <version> - <date>` section per released version,
one `###` heading per thing a person would notice.

It has three readers, and none of them can be satisfied by the other two:

- The **Release notes** check on every pull request fails when `Directory.Build.props`
  changes `VersionPrefix` and no section exists for the new version. This is the gate that
  matters, because the notes get written while the change is fresh, by the person who made it.
- **Azure Pipelines** writes that section into the GitHub release body. It used to be the
  single line `SQLBI Whiteboard <version>.`, which told a reader nothing; `addChangeLog`
  would have listed commit subjects, which do not say what a person gets.
  The step runs before the release is created, so an unwritten changelog stops the release
  instead of being noticed afterwards.
- **Publish site** renders every section into `site/changelog.html`, between its
  `<!-- releases:start -->` and `<!-- releases:end -->` markers, and refuses to deploy a
  published release that has no section. The page carries the notes as HTML rather than
  fetching them from the GitHub API as it used to, so they are readable without scripting
  and findable by a search engine.

Pre-release **Dev** builds are deliberately absent: they come from every merge to `main`
and would bury the releases people actually choose between. The release-time check exempts
them.

The renderer handles the subset the changelog is allowed to use — `###` headings,
paragraphs, lists, links, `code`, and **bold**. Anything outside that subset appears as
plain text rather than as broken markup. Because we write the file ourselves, the subset
is treated as a style rule.

Two settings outside the repository have to be right, and each fails in its own quiet way:

- **Settings → Pages → Source: GitHub Actions.** With the default "Deploy from a branch"
  the workflow runs and deploys nothing.
- **Settings → Environments → `github-pages` → Deployment branches and tags** must allow a
  branch rule for `main` *and* a tag rule for `v*`. A release event runs on the tag, so
  without the tag rule every release-triggered run is rejected within seconds while pushes
  to `main` keep working — which means the manifests quietly stop tracking releases and the
  download page keeps offering an old version. That is precisely what happened between
  0.9.3 and 0.9.4.

A third failure has no setting behind it and shows no error. **A deployment can report
success and still not be what the site serves.** For 1.0.0 the release-triggered run waited
for the release, wrote the correct manifests, uploaded them, and deployed them; GitHub
recorded that deployment as successful and marked the previous one inactive; and
whiteboard.sqlbi.com went on serving the deployment from twenty minutes earlier, download
page and all. Re-running the workflow published the same files and they were live
immediately.

Nothing upstream of the site reports that, so the workflow now reads the manifests back
from the live domain after deploying and fails if they are not the ones it just wrote
(`scripts/verify-published-site.ps1`, which also runs by hand against any folder holding a
`CNAME` and the manifests). It compares against the deployed files rather than the newest
release, because a pre-release deployment leaves `stable.json` untouched and that is
correct.

**It kept happening on releases because of the ref they deployed from.** A Pages deployment
made from a **tag** is not served unless it is the first deployment of that commit. A
deployment from a **branch** supersedes whatever is live, first or not. By the time a
release is published, its commit has usually been deployed from `main` already — the tag,
the pre-release tag and `main` are all one commit — so the release's own deployment is
created, reported as succeeded by `deploy-pages`, and never served.

The evidence, once the verify step existed to make it visible: pushes passed 9 of 9 and
manual runs 8 of 8, while release-triggered runs passed 7 of 23. Commit `f169379` settles
it — deployed from `main` at 13:59 it went live; deployed from tag `v1.2.2-dev.3286` at
14:20 it stalled, and stalled again on a second attempt in the same run. Deploying twice
was tried as a fix and does not work, because both attempts are on the same tag.

So **a release does not deploy the site.** The `redeploy` job asks this same workflow to
run on `main`, passing the release tag as an input so the manifests still wait for the
release to appear. `workflow_dispatch` is one of the two events GitHub exempts from the
rule that `GITHUB_TOKEN` cannot start another workflow run, so this needs no personal
access token. A release therefore produces two runs: a three-line dispatcher on the tag,
and the deployment on `main`.

A failure in the verify step should now mean something genuinely new. Re-run **Publish
site** on `main` with the tag left empty; if that fails too, look under **Settings →
Environments → `github-pages`** for a deployment stuck in progress on that commit.

### Azure Pipelines

`.azure/pipelines/build-whiteboard.yaml`, in the `SQLBI Whiteboard` Azure DevOps project,
is the only place that signs. A merge to `main` starts it unless the change is only
`docs/`, `site/`, `vscode/`, `.github/`, or top-level markdown. It can also be started with
**Run pipeline**.

Parameters:

| Parameter | Default | Purpose |
| --- | --- | --- |
| `verbosity` | `normal` | MSBuild verbosity |
| `sign` | on | Code sign binaries and MSIs |

Three variable groups must be authorized for the pipeline. Their contents stay in Azure
DevOps, not in this repository:

- **SQLBI-CodeSigning** — vault URL, tenant, client, secret, certificate name (decision 1).
- **SQLBI.Whiteboard** — product settings. The version is not among them.
- **SQLBI-StoreSubmission** — Partner Center tenant, client, secret, and seller id. Declared
  on the Store stage rather than at pipeline level, so the build and signing stages cannot
  read it.

> **The Store tenant is not the signing tenant.** The Partner Center account is associated
> with a different Microsoft Entra tenant than the one this pipeline signs in, so the two
> credentials are different principals in different directories. That is also why every
> variable in the Store group carries a `Store` prefix: two groups defining a bare
> `TenantId` would collide, and Azure DevOps resolves a collision between groups silently.

Signing uses `AzureSignTool` against the certificate in Azure Key Vault.

> **When adding a new first-party assembly, add it to the signing step.** The installer
> harvests new files automatically, so an unsigned assembly ships silently beside a signed
> executable. This has already happened once. The VS Code extension is not an assembly and
> is not signed here.

Stages: **Build** produces every installer variant plus an unsigned released-channel
MSIX, **PreRelease** publishes the pre-release channel to GitHub, **Release** is gated
by approvals on the `whiteboard-release` environment and uploads the released-channel
installers **that the same run already produced** (decision 9), and **Store** submits that
run's MSIX to Partner Center.

Creating a GitHub Release uses the `sql-bi write assets` service connection
(`contents: write`).

### Versioning

`VersionPrefix` in `Directory.Build.props` is the only place the **desktop** product
version is written. Everything in the installer derives from it:

- assemblies are stamped `major.minor.<days since 2000-01-01>.<seconds since midnight / 2>`,
  the algorithm MSBuild and the Bravo pipeline use, so every matrix job in a run stamps the
  same number;
- the informational version is the plain `major.minor.patch`;
- artifact and installer file names use it directly.

The VS Code extension does not read `VersionPrefix`.

### Releasing

The agreed shape, now in use for the pre-release path:

1. A maintainer bumps `VersionPrefix` in a pull request when the number should change.
2. The merge to `main` builds, signs, and publishes the pre-release channel to a GitHub
   prerelease.
3. Promotion is an approval on the Release stage of **that** run. It publishes the
   already-built released-channel artifacts — nothing is rebuilt.
4. The Store submission and the winget submission both follow from the published release,
   the first as a pipeline stage and the second as a GitHub Action. Neither gates the
   download being available.

### Release manifests

`stable.json` and `dev.json` describe the newest release on each channel: version, tag,
publication date, and for each installer its name, URL, size, and SHA-256.

They are served from the site, at <https://whiteboard.sqlbi.com/stable.json> and
`/dev.json`, and generated into each Pages deployment by
`scripts/build-release-manifests.ps1` rather than committed. Publishing a release
redeploys the page, which is what keeps them current.

Two things decided that shape:

- The manifests are built from the GitHub releases API, which reports a SHA-256 digest for
  every asset. Nothing has to be downloaded or re-hashed, and the manifests describe
  releases published before the script existed rather than only later ones.
- They are served from the site rather than attached to a release because
  `github.com` release-asset URLs send no `Access-Control-Allow-Origin` header. A browser
  cannot read a manifest published as a release asset; `api.github.com` does allow it,
  which is why the download page's fallback still works.

A channel with no published release produces no file. The contract is that the file
existing means a release exists, so a consumer that gets a 404 knows to fall back rather
than having to interpret an empty manifest.

Two properties of the releases API are easy to be caught by, and the script now handles
both:

- **It lags publication.** A release event fires seconds before the release appears in
  `/releases`, so a run triggered by one can read a list that does not contain it yet and
  write a manifest describing the *previous* version — while reporting success. The
  workflow passes the tag being published as `-ExpectTag`, and the script waits for it to
  appear rather than trusting the first answer. It fails after ten attempts instead of
  writing a stale manifest, because a failed run is noticed and can be re-run, and a stale
  manifest would go unnoticed. 0.9.5 shipped with `stable.json` still on 0.9.4 for this reason.
- **It does not order by publication.** The list is ordered by `created_at`, which for a
  release is the date of the commit its tag points at, not the moment it was published — so
  a pre-release built from a later commit sorts above a release promoted from an earlier
  one. The script sorts on `published_at`, because "newest" here means most recently published.

The download page reads `stable.json` first and falls back to the API, so it makes no API
call at all on an ordinary visit.

The in-app update check reads the same files, one a day at most, and picks the file by
channel: a released copy asks `stable.json`, a pre-release copy asks `dev.json`. That
second half is the reason these are published beside the site rather than attached to a
release - `releases/latest/download/` resolves only to the newest full release, so a
manifest published that way cannot describe the pre-release channel at all. If the site
cannot be reached the check falls back to reading the newest release tag from GitHub,
which gives less information than a manifest but never reports a stale "up to date".

Versions in the manifest are compared on `major.minor.patch` only; the `-dev.<build>`
suffix is deliberately ignored, so a pre-release copy is told about the next version
rather than about every rebuild of its own.

### winget

`.github/workflows/publish-winget.yml` submits a released version to
microsoft/winget-pkgs when a release is published, and can be re-run by hand for a release
whose first attempt failed. The release is published before its installers are attached, so
the workflow reads it again until both MSIs are uploaded, for up to five minutes; 1.7.9
failed before it did. Pre-releases are skipped, because the Dev channel is a separate product
so it can sit beside a released copy (decision 7), and a package manager that installed it
on `winget install SQLBI.Whiteboard` would defeat that.

`wingetcreate` downloads each installer, computes its own SHA-256, and reads the
`ProductCode` out of the MSI, so those values are derived from the bytes being submitted
rather than copied. `installer/winget/` holds the seed manifests for the first submission
and stays as the reviewable record of what was sent.

From 1.7.5 the workflow runs `wingetcreate update --out` and `wingetcreate submit` as two
steps rather than `update --submit`, because `update` copies the previous manifest and has
no option to add a dependency. Between them, `scripts/winget-dependencies.ps1` adds
`Microsoft.EdgeWebView2Runtime` to the installer manifest (decision 34). The script leaves
a manifest that already declares it alone, and fails on a dependency block it did not
write. To try it without submitting, run `wingetcreate update` with `--out` and no token,
then the script on that folder, then `winget validate --manifest` on the version folder.

It runs beside the release rather than inside it, for the same reason as the Store
submission (decision 13), because a submission is a pull request against someone else's repository, reviewed
by people, and it can sit for days. Nothing about the download being available depends on
it.

The first submission had to be made by hand, and nothing else worked until it had merged,
because `wingetcreate update` reads the previous version's manifests out of winget-pkgs, so while the
identifier is absent every run of this workflow fails with
`manifests/s/SQLBI/Whiteboard was not found`.

Ours went in on 20 August 2026 as
[microsoft/winget-pkgs#421386](https://github.com/microsoft/winget-pkgs/pull/421386) and
merged on 24 September 2026 at 1.2.2, so every release from 0.9.3 to 1.6.2 has a failed
run of this workflow behind it. Two things held it up: a `Needs-CLA` label that stayed on
the pull request while the `license/cla` check itself was green, and an in-place update of
the manifests from 0.9.2 to 1.2.2 on 2 September, which disarmed the auto-merge the bot had
armed when validation passed and did not arm it again. Leave a submission under review alone, even
when it is behind; once the identifier is in, a stale version is corrected by an ordinary
update.

The releases published in the meantime were caught up with one **Run workflow** on
**Publish to winget**, which submits the newest released version and skips the ones between.
After that each release submits itself.

`wingetcreate` opens each pull request from a fork of winget-pkgs owned by the token's
account, and syncs that fork with upstream first. GitHub refuses the sync when upstream has
changed anything under `.github/workflows` since the last one, unless the token carries the
`workflow` scope, and the run then fails with `The forked repository could not be synced
with the upstream commits`. winget-pkgs edits its workflows often, so without that scope the
failure returns whenever a release comes after such an edit. The immediate fix is
**Sync fork** on the fork's page, or `gh repo sync <owner>/winget-pkgs`, followed by
**Run workflow**.

`WINGET_TOKEN` is a repository secret holding a GitHub personal access token, and the
workflow cannot succeed without it. Two constraints on that token are easy to get wrong:

- It must be a **classic** token. `wingetcreate` does not support fine-grained tokens, and
  fine-grained is what GitHub offers first now.
- The scopes are `public_repo` and `workflow`, not full `repo` - winget-pkgs and the fork
  are both public, and `workflow` is what lets the fork be synced, above. Adding
  `delete_repo` lets `wingetcreate` clean up the fork it created when a submission fails,
  rather than leaving one behind each time.

`wingetcreate` forks winget-pkgs and opens the pull request as whoever owns the token, so
it is an identity rather than only a permission, and `GITHUB_TOKEN` cannot stand in.

Locally, `wingetcreate` needs no token at all: run it without `--token` and it uses a
browser OAuth flow, which is what its own documentation recommends, because a token on the
command line ends up in shell history.

### Microsoft Store

The **Store** stage of the Azure pipeline submits the released MSIX to Partner Center. It
depends on **Release**, so it runs only for a build that was actually promoted, and only
after the GitHub release exists — by the time a submission can fail, every download is
already published. Certification runs unattended in under an hour, and gates nothing
either way (decision 13).

`UseMSStoreCLI@0` installs the [Microsoft Store Developer CLI][msstore]; `msstore
reconfigure` authenticates with the `SQLBI-StoreSubmission` group, and `msstore publish`
uploads the package against Store product `9NN5N0L2TMTF`.

**`--uploadTimeout` is not optional.** Left unset, the CLI passes zero to the blob
client's `Retry.NetworkTimeout`, so every upload attempt is cancelled the instant it
starts and the publish fails with `Retry failed after 6 tries` and a configured timeout of
`0:00:00` — which reads like a network fault and is not one. The Learn documentation does
not mention the option; `msstore publish --help` does. It is per attempt, so
`storeUploadTimeoutSeconds` is set generously rather than tightly. Credentials are passed through
the environment rather than the command line, because the agent echoes a native command
line and log masking does not catch every case.

[msstore]: https://learn.microsoft.com/windows/apps/publish/msstore-dev-cli/overview

Three things about it are deliberate:

- **It takes the MSIX from the `drop-x64-true` artifact by name.** Both matrix jobs pack a
  released-channel MSIX and `build-msix.ps1` names them identically —
  `SQLBI.Whiteboard.<version>.x64.msix` carries no flavour — so a recursive search of the
  workspace could just as easily submit the framework-dependent package, which needs a .NET
  runtime the Store cannot assume. Naming the artifact makes that unreachable, and the stage
  fails rather than guessing if the count is not exactly one.
- **It submits packages only.** Listing text, screenshots, and **What's new** carry over
  from the last published submission untouched. Changing them is `msstore submission
  updateMetadata` and stays a deliberate act in Partner Center, recorded in
  `installer/msix/STORE-LISTING.md`.
- **It clears an abandoned submission, and only that.** A failed upload leaves a created
  but empty submission behind, which would block every later attempt — one failure would
  wedge the automation until someone visited Partner Center. Status `PendingCommit` means
  exactly that case: created, never committed, nothing in certification. The stage deletes
  it and continues. Every other status is left alone and fails the stage, because an
  in-flight submission may be a person's listing edit and a pipeline must not discard it.

The first submission was manual, on 20 August 2026 for 0.9.2, because the listing,
screenshots, and age rating are one-time work no API performs. The automation was held
until it had succeeded, so an API failure could never be confused with an incomplete
listing. The winget submission followed the same reasoning, reached independently.

Clearing **Submit the released MSIX to the Microsoft Store** in **Run pipeline** promotes a
release without touching the Store.

### Verification before a public release

Walked in full for 1.0.0, which is the first release it was done for. Everything above is
proven by every release that ships; this list is the part that had only ever been reasoned
about, because nothing before it installs the result.

Worth repeating whenever the installer authoring changes, since that is what these steps
actually exercise — a missing shortcut, a file association an uninstall left behind, or
SmartScreen on a fresh reputation are invisible to every check that runs earlier.

- `signtool verify /pa /v` on each MSI.
- Install, upgrade, and uninstall for each scope; confirm uninstall removes the install
  folder, both shortcuts, and the file association.
- Double-click a `.wboard` file and confirm it opens in the released build.
- Install released and pre-release together; confirm both run, settings stay separate, and
  boards still open in the released copy.
- Run an installer on a clean machine and confirm SmartScreen does not warn.
