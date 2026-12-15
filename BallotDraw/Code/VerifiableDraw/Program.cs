// Runs the verifiable ballot draw. See Cli.cs for the commands, and
// ReadMe.md for how the draw works.
//
//   dotnet run -- check INPUT.yaml
//   dotnet run -- draw INPUT.yaml [OUTPUT.yaml] [--seed HEX] [--input-sha256 HEX]
//   dotnet run -- verify INPUT.yaml OUTPUT.yaml [--input-sha256 HEX]

using System;
using VerifiableDraw;

return Cli.Run(args, Console.Out, Console.Error);
