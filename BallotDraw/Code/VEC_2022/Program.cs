// Runs the VEC's 2022 ballot draw code (BallotDrawHelper.cs, unchanged)
// for draws of 3 to 15 candidates, and prints the positions drawn.

using System;
using BallotDrawRandNumGen.WebApi;

var helper = new BallotDrawHelper();

for (int count = 3; count <= 15; count++)
{
    int[] positions = helper.GenerateRandomPositions(count);
    Console.WriteLine($"{count,2} candidates: {string.Join(", ", positions)}");
}
