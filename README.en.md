# Jixiang UI Review 2.1.1

[简体中文](README.md) · [Windows x64 portable download](https://github.com/382985393-source/jixiang-pick/releases/download/v2.1.1/JixiangPick-2.1.1-Win.zip) · [Offline source and SHA-256](https://github.com/382985393-source/jixiang-pick/releases/tag/v2.1.1) · [Changelog](CHANGELOG.md)

Review HTML and CSS on Windows. Check rendered layouts at phone, tablet and desktop widths, try fixes on a copy and compare screenshots. Local checks and quick fixes work without an AI account.

1. Extract the full archive to a writable non-system drive on Windows 10/11 x64 with .NET Framework 4.8.
2. Open **PickStudio.exe** with Edge or Chrome installed. For static offline checks, open **JiXiangPick.exe**.
3. Load the example or your HTML, review findings and try a fix. Export a copy or an offline report before closing.

![Side-by-side preview with recheck results for the sample page](studio/docs/en-recheck.png)

In this example, three of four page findings pass the recheck. The skipped heading level still needs human review.

## Fixes and evidence

Choose Example, Quick fix, then Compare. Click a finding to limit the selection. The shortcut requires the same selector, finding and remedy at 360, 768 and 1280 px. It can adjust text contrast, type size, line height and small controls. It adds CSS to an HTML copy and measures again. Check Changes before applying or use Undo. This path does not require an AI account.

Counts group each selector and rule. Each width is rechecked independently. Missing elements, incomplete checks and unverifiable changes remain unverified. A finding can pass at one width and remain at another, appearing in both groups. Source findings are separate. Screenshots include up to 3,200 CSS pixels, with a warning if cropped. Images sent to assistants may include content below the fold.

Save report creates an offline HTML file under pick-data/exports. Screenshots are optional. Reports omit source code but can include selectors, file names and page content. Review before sharing. Use Open folder to see exports. Personal data and copies are excluded from the application package.

## Design studio

Unzip to a writable non-system drive on Windows x64. Open PickStudio.exe or click Design studio in JiXiangPick.exe. Requires an installed Edge or Chrome. The package includes the Node runtime, Playwright Core and a separate Impeccable detector. The classic review window remains available.

- Open a local project, HTML and CSS files, or edit a pasted page. Inspect live layout at 360, 768 and 1280 CSS pixels. Click an issue or a screenshot element, compare local designs and view code changes. Apply and Undo affect a copy. Export writes a new ZIP in pick-data/exports with loaded files only. Keep your original project. Unexported changes are lost when the page closes or reloads.
- Local pages run in a separate offline browser with scripts, no external resources, no application build server and no account cookies. Use trusted source. The studio accepts up to 120 UTF-8 source files within 540,000 serialized bytes. Typical inputs include HTML, CSS, JS, TS, JSX, Vue, Svelte, JSON, SVG and Markdown. Missing assets or unbuilt modules can affect rendering. A source tree without an HTML entry receives static checks only.
- Use a public HTTPS link without credentials, query or fragment. Up to three redirects are allowed after checking each destination and its public IPv4 addresses. By default, the app loads same-origin styles, images and fonts without scripts. Only enable Run scripts for a trusted page. It allows inline code, same-origin .js and .mjs scripts and static .json files in isolation, without login, cross-origin assets, form submissions or live API calls. For signed-in or complex pages, load studio/extension as an unpacked extension in Chrome or Edge developer mode and click its icon to inspect the active tab. Browser and page restrictions can prevent use.
- If the page has eligible fixes, Try CSS replays a cached copy without requesting the original site again. Dynamic replay requires confirmation. Export the CSS suggestions and verify selectors and specificity in the original project. The website remains unchanged.
- The Assistant tab offers 24 tasks. Codex can receive three screenshots and edit an isolated workspace. Claude Code and Antigravity use source and measured evidence. Install and sign in to the selected tool separately. No model runs until you confirm the files and scope. The external service may receive source, local design documents, screenshots, instructions and results, and may charge usage. Remove private information first. Public URL reviews are read-only. Check real behavior before using generated code.
- Every candidate is rechecked. An optional second repair is limited to one extra authorized call when critical findings decrease but remain. Compare and inspect remaining findings before applying. Extract styles in Context. Save and load project-specific memory locally by name or add PRODUCT.md and DESIGN.md to a copy. Context in the editor is shared with local-project assistants when confirmed. The private pick-data folder also holds browser state, exported files and assistant workspaces. Do not redistribute this folder.
- The detector catalog contains 63 rules. Some require live pages, design-system configuration or specific inputs. Studio uses a sanitized static copy without project configuration plus a separate rendered DOM scan. It does not execute all 63 rules on every page. The overlay uses the DOM scan. Checks are bounded. No matches do not certify a design.

## Command line and integration

Run `./scripts/PickCheck.ps1 -Target ./src -Format json` on a trusted local project. Other formats are text, sarif, github, gitlab and catalog. The bundled detector exits 0 for clean, 2 for findings, 1 for errors. See scripts/ci-example.yml and scripts/pre-commit.sample. Review your permissions and paths before enabling. Use `vendor/impeccable/impeccable.exe detect --help` for other options. Its optional `install --scope=project --no-hooks` command installs the original provider skills in the current trusted project and may use the network. Run it separately if needed. No global skills, hooks or extensions are installed by this package. This independent application provides its own workflows. The third-party detector has its own license.

## Classic static review

For high-DPI displays use Windows 10/11 with .NET Framework 4.8. Extract the complete archive and keep the matching .exe.config next to each application. Windows display scaling is respected without changing system settings. Preserve any edits in an older window before reopening the updated app.

Run JiXiangPick.exe on Windows. Choose Example or open HTML and its linked stylesheets together. Filter by priority and press Enter to locate a finding. Ctrl+Enter runs the review, F6 changes focus and F1 opens help. Edits are held in memory. Save your work separately. The checklist omits raw declaration values. Check the contents before sharing.

The static CSS and HTML checker does not run submitted pages or contact the network. Estimates at 360, 768 and 1280 px cannot verify complex selectors, scripts, actual fonts or visual quality. Verify those in the target browser. Limits are 100 files, 200,000 characters per input or combined page with styles, 4 million total and 250 retained details.

Use --self-test, --check page.html theme.css or --stdin. Add --assistant for the checklist. Redirect stdout to capture the report. Exit code 0 means no high-priority findings, 1 indicates high-priority findings and 2 signals invalid input or incomplete checks. JIXIANG_TEST_DETAILS=1 prints per-test results. JIXIANG_ACCEPTANCE=1 opens the verification window after self-tests and renders only fixed examples.

## Build from source

The **Source.zip** release asset includes the dependencies. A Git clone or GitHub-generated archive omits runtime files. Place the matching Win.zip one folder above the checkout and restore the dependencies first. The script reads only listed files from the local archive, checks SHA-256 digests and stops on modified files.

```powershell
.\scripts\Restore-Dependencies.ps1 -Archive ..\JixiangPick-2.1.1-Win.zip
.\build.ps1
```

Run .\build.ps1 in Windows PowerShell on a non-system drive with .NET Framework 4.8 and its C# compiler to build both versions. Create qa/evidence, run .\build.ps1 -TestUI -Destination qa and then python tests/desktop.py check all with Python 3 for isolated desktop and rendering tests. Run python tests/dpi.py delivery to compare both application windows with the actual monitor DPI and work area.

## License

Source available under [Community License 1.0](LICENSE). Personal use, internal business use and free redistribution are allowed under the terms. Paid resale, rebranding for sale, paid bundles and paid hosted services require a separate written commercial license. Preserve the credits and [NOTICE.md](NOTICE.md). Third-party components retain their own licenses. This independent project is unaffiliated with the credited projects.
