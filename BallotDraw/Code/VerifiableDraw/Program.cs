// Runs the verifiable ballot draw.
//
// Usage: dotnet run -- INPUT.yaml SEED [OUTPUT.yaml]
//
//   INPUT.yaml   candidate lists, in the format described in Data/Candidates
//   SEED         the shared seed, as hexadecimal
//   OUTPUT.yaml  where to write the result (default: print it)

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using VerifiableDraw;

if (args.Length < 2 || args.Length > 3)
{
    Console.Error.WriteLine("Usage: dotnet run -- INPUT.yaml SEED [OUTPUT.yaml]");
    return 1;
}

string seed;
try
{
    seed = Draw.NormaliseSeed(args[1]);
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

// The program's version, including the git commit it was built from.
string version = typeof(Draw).Assembly
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

List<Seat> seats;
try
{
    seats = Draw.ReadInput(args[0]);
}
catch (Exception e) when (e is IOException || e is InvalidDataException
                          || e is YamlDotNet.Core.YamlException
                          || e is InvalidCastException || e is KeyNotFoundException)
{
    Console.Error.WriteLine($"Can't read the input file {args[0]}: {e.Message}");
    return 1;
}
string output = Draw.WriteOutput(args[0], seed, version, seats);

if (args.Length == 3)
    File.WriteAllText(args[2], output, new UTF8Encoding(false));
else
    Console.Out.Write(output);
return 0;
