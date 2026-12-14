# Environment

The machine this work was done on, recorded so results can be reproduced. When anything here changes, add a new dated entry and keep the old ones.

## 2026-12-13

| Item | Version |
| --- | --- |
| Operating system | Ubuntu 24.04.5 LTS (Noble Numbat), Lubuntu desktop (LXQt), running as a virtual machine |
| Kernel | Linux 7.0.0-44-generic, x86_64 |
| Git | 2.43.0 |
| Python | 3.12.3 |
| pdftotext, pdfinfo (Poppler) | 24.02.0 |
| sha256sum (GNU coreutils) | 9.4 |
| .NET SDK | 10.0.116 (runtime 10.0.16), from Ubuntu's `dotnet-sdk-10.0` package via `Setup/install-dotnet.sh` |
| Python packages (in a separate virtual environment) | xlrd 2.0.2, openpyxl 3.1.5, PyYAML (for checking) |
| NuGet package | YamlDotNet 18.1.1 (used by `VerifiableDraw`) |
| LibreOffice | installed, not used |
| Vim | 9.1 |
| Claude Code | 2.1.346, model Claude Opus 5.5 (`claude-opus-5-5`) |

### What each tool was used for

- **pdftotext:** extracting text from the Electoral Act 2002 and the 2022 audit PDF, including the C# code in `BallotDraw/Code/VEC_2022/`.
- **pdfinfo:** reading the audit PDF's page count and metadata.
- **sha256sum:** the fingerprint of the audit PDF in `BallotDraw/History/`.
- **Python:** small edits to text files.
- **xlrd, openpyxl:** reading the VEC's spreadsheets for `Data/Candidates/`.
- **.NET SDK:** compiling and running the VEC's `BallotDrawHelper.cs` to confirm the transcription builds and works.

## 2026-12-14

Changes since 2026-12-13:

| Item | Version |
| --- | --- |
| NuGet package | ExcelDataReader 3.9.0 (used by `Data/Candidates/BuildCandidates`, which replaced the Python script) |
| NuGet package | xunit.v3 4.0.4 (used by the test projects), run by the Microsoft Testing Platform (set in `global.json`) |

- **Python, xlrd, openpyxl:** no longer used by anything in the repository. `Data/Candidates/` is now built by C# code.
