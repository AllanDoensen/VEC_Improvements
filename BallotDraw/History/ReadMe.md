# History

Copies of published documents about the VEC's ballot draw, kept here as a record. They're stored as they were downloaded, without changes, so they can be cited even if the originals move or are taken down.

## Documents

### BMM Australia, *Ballot Draw Review* (VEC.1009.01), 18 July 2022

File: [`2022-07-18_BMM_Ballot_Draw_Review_VEC.1009.01.pdf`](2022-07-18_BMM_Ballot_Draw_Review_VEC.1009.01.pdf)

An independent audit of the VEC's computerised ballot draw software, prepared by BMM Australia for the VEC. It reviewed the random number generator and the shuffle algorithm, ran statistical tests on the output (Knuth's empirical tests, Diehard and NIST SP 800-22), and includes the draw source code (`BallotDrawHelper.cs`). A transcribed, runnable copy of that code is in [`../Code/VEC_2022/`](../Code/VEC_2022/). It concluded that the software produces uniformly distributed random draws fit for purpose.

Points relevant to this project:

- The software takes its randomness from the server's own secure random number generator, "with no user managed seeding involved". So a draw can't be reproduced or independently checked afterwards.
- It reviewed a new version of the software. An earlier version was reviewed by BMM in August 2020 (report VEC.1007.01), which isn't held here.
- The VEC says that for the 2026 election it certified the software hadn't changed since this audit.

| | |
| --- | --- |
| Published by | Victorian Electoral Commission, linked as "Download the audit report" from [Become a state election candidate](https://www.vec.vic.gov.au/candidates-and-parties/become-a-state-election-candidate) |
| Original URL | https://www.vec.vic.gov.au/-/media/30fa894c534f4cceb69bb2d52f087fb3.pdf |
| Downloaded | 13 December 2026 |
| Size | 295,209 bytes, 9 pages |
| SHA-256 | `5217c85bbe612717f2549da8bbd8232209b5fe0376c670d8b168d6366915463e` |

The SHA-256 fingerprint lets anyone confirm that this copy hasn't been altered.

Copyright in this document belongs to its authors and publisher. It is included here for reference and isn't covered by this repository's MIT licence.
