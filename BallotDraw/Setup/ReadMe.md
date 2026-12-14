# Setup

Scripts that set up a machine to reproduce the work in this repository.

## `install-dotnet.sh`

Installs the .NET SDK, which is needed to build and run the C# code in this repository, such as the VEC's ballot draw code in [`BallotDraw/Code/`](../Code/).

### Requirements

- Ubuntu. Tested on Ubuntu 24.04 LTS. The script stops with an error on other systems.
- `sudo` access. You'll be asked for your password.

### Usage

From the top of the repository:

```bash
./BallotDraw/Setup/install-dotnet.sh
```

This installs .NET 10, the current long-term-support version. To install a different version, give it as an argument:

```bash
./BallotDraw/Setup/install-dotnet.sh 8.0
```

### What it does

1. Checks that the system is Ubuntu.
2. Stops if that .NET SDK version is already installed.
3. Updates the package lists and installs `dotnet-sdk-<version>` from Ubuntu's own package repositories, so there's no need to add Microsoft's.
4. Lists the installed SDKs.

Running it again is safe. If the SDK is already there, it does nothing.

### Check it worked

```bash
dotnet --version
```

### Note on usage data

By default, the .NET command-line tools send anonymous usage data to Microsoft. To turn this off, add the following line to `~/.bashrc`:

```bash
export DOTNET_CLI_TELEMETRY_OPTOUT=1
```

### Other systems

See Microsoft's [.NET install guide for Linux](https://learn.microsoft.com/dotnet/core/install/linux), or the guides for Windows and macOS on the same site.
