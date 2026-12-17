# WinUI navigation benchmark

This exercises eight sidebar destinations and four additional tab destinations via NavigationView and SelectorBar. The probe runs inside a separate unpackaged x64 Release copy in obj. Its HTTP handler supplies synthetic data after a 35 ms delay, including FX quotes. The copy uses its own TestProfile, with no backend, production account, or database access.

## Run locally

From the WinUI project directory, with Windows animations enabled and the window visible, run the following in PowerShell 7. Replace 90 with the display refresh rate in Hz. Use a fresh label after changing the code.

~~~powershell
./scratch/navigation/Build.ps1 current
./scratch/navigation/Run.ps1 current -Foreign
./scratch/navigation/Run.ps1 current -Runs 2
node ./scratch/navigation/summarize.cjs 90 ./obj/navigation-current
~~~

Keep the window on the same screen. Avoid moving or covering it until the copy exits. Runs with the same label and index replace their previous JSON. The regular route visits all twelve destinations twice, then loops among Analytics, Transactions and Dashboard, then Settings and Budgets. Each timed sample starts just before selection and ends after a 520 ms delay following selection dispatch. A blocked dispatcher can extend the interval. A further 110 ms separates samples. The dashboard is already loaded at startup.

The fixture contains 30 transactions, 12 categories, six assets, six goals, six debts, six plans, five income sources and 30 daily spending points. The FX run exercises USD goals and debts in an INR profile and counts preload attempts. It suspends preload work after 25 attempts to keep a regression from flooding the dispatcher. A healthy run needs one preload for each of Goals and Debts, with one simulated HTTP request shared via the rate cache.

After timing, the regular probe checks tab selection and Back, schedule preview, Dashboard limits, monthly budget totals and the first and last transaction rows, switches from daily to cumulative spending, checks the native horizontal bars, toggles all chart filters and resets them, checks back navigation and verifies that leaving Settings clears the password. It also checks that the Dashboard shows two cash flow lines and a savings area, then switches the range to three months. These checks are outside the reported performance samples.

For a visual check, use PowerShell 7.4 or later and run `./scratch/navigation/Run.ps1 current -Preview` after building the isolated copy. This opens a separate read-only sample profile with example figures. It skips the automatic navigation loop. Only the isolated build contains the sample HTTP handler.

## Reading the results

- loaded is the median selection-to-Loaded time. first and firstP95 use the first CompositionTarget.Rendered callback after Loaded. This measures a WinUI rendering milestone. Network completion and screen presentation are separate events. Percentiles use nearest rank.
- longest is the maximum RenderedEventArgs.FrameDuration in milliseconds. overBudget and over50 count individual measured XAML frames exceeding one refresh period and 50 ms respectively.
- slotsLost estimates extra refresh periods occupied by slow XAML renders. Each duration contributes max(0, ceil(duration / frame budget) - 1). A compositor animation may continue while the UI thread is busy. This estimate cannot establish the number of display frames actually dropped. Idle gaps between callbacks are excluded.
- cpuMs is mean process CPU time per sample across all threads. allocKiB is mean managed allocation per sample. peakWsMiB is the highest working set sampled at the end of a switch. Memory can vary with cache contents, photographs, garbage collection and other system load.
- Timings exclude sign-in, dialogs, real internet delays and user input before the selection changes. Use the same screen size, scale, power mode and route for comparisons.

## Local results on 13 December 2026

Two 35-switch runs per build, animations on, 90 Hz, window size 2304 × 1512 physical pixels. The sidebar was expanded. The file [measurements.csv](measurements.csv) includes individual XAML render durations. The baseline column is the working tree as it was before this performance pass. The cache10 build includes the fixes and keeps visited pages for the lifetime of the signed-in shell. It creates each page on demand. An intermediate build kept only three pages.

| Metric | Baseline | Intermediate | Final |
| --- | ---: | ---: | ---: |
| Median selection to Loaded, ms | 42.5 | 31.3 | 24.2 |
| Median selection to first render, ms | 118.5 | 76.8 | 46.4 |
| 95th percentile to first render, ms | 231.6 | 159.3 | 122.2 |
| First pass median, ms | 130.7 | 113.4 | 89.4 |
| Second pass median, ms | 99.6 | 84.2 | 45.1 |
| Short loops median, ms | 118.4 | 57.4 | 38.6 |
| XAML renders over 11.11 ms | 149 | 117 | 93 |
| XAML renders over 50 ms | 76 | 51 | 22 |
| Estimated missed refresh periods | 955 | 527 | 322 |
| Mean managed allocations per switch, KiB | 375.2 | 291.8 | 190.9 |
| Peak sampled working set, MiB | 286.1 | 249.8 | 242.1 |

| Page | Samples per build | Baseline median first render, ms | Final median first render, ms |
| --- | ---: | ---: | ---: |
| Dashboard | 10 | 180.0 | 53.9 |
| Transactions | 10 | 89.3 | 43.1 |
| Assets | 4 | 119.9 | 49.4 |
| Income Sources | 4 | 70.4 | 29.3 |
| Budgets & Plans | 4 | 82.3 | 50.8 |
| Goals | 4 | 192.6 | 43.1 |
| Debts | 4 | 84.3 | 48.3 |
| Analytics | 10 | 188.9 | 37.9 |
| Categories | 10 | 118.4 | 43.1 |
| Settings | 10 | 62.9 | 33.1 |

The baseline had 832 measured XAML renders and the final build had 867. Of the 22 remaining renders over 50 ms, 21 occurred in the first pass. Opening Analytics for the first time took 211.0 and 225.5 ms. A fresh screen still incurs XAML layout and chart initialization. With few samples per page and sequential runs, individual timings are indicative and depend on machine load.

In the separate FX test the baseline reached 27 preload attempts on Goals alone before leaving that page, including calls held by the guard. The final run made one attempt on Goals and one on Debts, with one simulated FX HTTP request total. Both final navigation runs passed the scrolling, chart-filter, back and Settings password checks. The Transactions repeater realized 13 rows initially and 15 at the bottom out of 30.

## Dashboard and Analytics redesign

The comparison below uses fresh runs of the previous ten-page cache build and the redesigned build on the same computer. Both used the same route and window, with animations on and 70 selections per build. The new chart fixture adds six monthly income and expense points and supplies valid INR reference metadata. The times include other work on the desktop and are specific to this test session. The earlier results above were recorded in a separate session.

| Metric | Previous build | Redesign |
| --- | ---: | ---: |
| Median first render, all pages | 76.0 ms | 83.9 ms |
| 95th percentile first render | 201.1 ms | 201.5 ms |
| Dashboard median first render | 84.7 ms | 113.3 ms |
| Analytics median first render | 50.4 ms | 81.2 ms |
| Analytics slowest first render | 270.9 ms | 169.2 ms |
| Renders over 50 ms | 69 | 87 |
| Estimated missed refresh periods | 646 | 897 |
| Mean managed allocation per selection | 211.2 KiB | 193.4 KiB |
| Peak sampled working set | 264.2 MiB | 268.5 MiB |

Median switching latency increased, most noticeably on the two chart pages. Reusing charts and skipping unchanged series avoided some managed allocations. The app still has to lay out and render the extra native controls. Both final runs passed the checks described above. Two development variants crashed during testing. The final build uses a category axis for the day and category labels and a linear axis for amounts.

The interactive preview shows sample INR figures. The normal app uses the configured analytics API. Recent trends use the latest three or six months returned by that API. The selected month controls the Analytics totals, daily chart and category breakdown. Portfolio is the current asset balance. The API does not supply a historical net worth series.
