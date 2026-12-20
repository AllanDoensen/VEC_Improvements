// Runs the verifiable ballot draw. See Cli.cs for the commands, and
// ReadMe.md for how the draw works.
//
//   dotnet run -- check REQUEST.yaml
//   dotnet run -- publish REQUEST.yaml [PUBLISHED.draw.yaml]
//   dotnet run -- draw PUBLISHED.draw.yaml [RESULT.result.yaml] [--fingerprint HEX]
//   dotnet run -- verify PUBLISHED.draw.yaml RESULT.result.yaml [--fingerprint HEX]

using System;
using VerifiableDraw;

return Cli.Run(args, Console.Out, Console.Error);
