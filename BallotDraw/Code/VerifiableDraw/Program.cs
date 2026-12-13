// Runs the ballot draw for 3 to 15 candidates using a seed, and prints the
// positions drawn. The same seed always gives the same result.
//
// Usage: dotnet run [seed text]
// The seed text is turned into bytes as UTF-8. Default: "example seed".

using System;
using System.Text;
using BallotDrawRandNumGen.WebApi;

string seedText = args.Length > 0 ? args[0] : "example seed";
byte[] seed = Encoding.UTF8.GetBytes(seedText);

Console.WriteLine($"Seed: \"{seedText}\"");

var helper = new BallotDrawHelper();

for (int count = 3; count <= 15; count++)
{
    int[] positions = helper.GenerateRandomPositions(count, seed);
    Console.WriteLine($"{count,2} candidates: {string.Join(", ", positions)}");
}
