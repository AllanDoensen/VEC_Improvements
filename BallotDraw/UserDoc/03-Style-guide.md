# Style guide for draw requests

This guide suggests how to name the draws and write the entries in a draw request for a Victorian state election. For how to write the draw request itself, see [Writing the draw request](02-Writing-the-draw-request.md). The terms used here, such as draw, entry and published draw file, are defined in the [overview](01-Overview.md#4-key-terms).

## 1. About this guide

**This is a guide only.** The style for each election should be defined by the VEC. The VEC knows its own ballot paper rules, and they can change from one election to the next.

The draw program doesn't check anything in this guide. To the program, a draw name and an entry are just text: it puts the entries of each draw in a random order, whatever they say.

What matters is that the VEC decides the style before its staff write the draw request, and uses it the same way throughout. Then candidates, parties and the public can read the published draw file and the draw result easily, and draw requests look the same from one election to the next.

The suggestions here follow the VEC's practice at the 2018, 2022 and 2026 state elections. The examples in section 6 use them.

## 2. Legislative Assembly districts

Make one draw for each district, named as the district is named, for example `Albert Park District`.

Write each candidate as their name exactly as it is to appear on the ballot paper, in the form `SURNAME, Given names`, followed by their registered party name in brackets:

```yaml
  Albert Park District:
    - TAYLOR, Nina (Australian Labor Party - Victorian Branch)
    - KING, Adrian William
```

## 3. Candidates with no party

For an independent, or any other candidate who is not endorsed by a registered party, write the name only, with nothing after it:

```yaml
    - KING, Adrian William
```

Don't add `(Independent)`, `(None)`, `(-)` or empty brackets.

## 4. Legislative Council regions

### 4.1 Two draws for each region

A region's draw is in two parts, as the VEC does it: the order of the groups in the columns above the line, then the order of any candidates who are not in a group, who come after every group. Make these two separate draws:

- `<region name>, groups`, with one entry for each group
- `<region name>, ungrouped candidates`, with one entry for each ungrouped candidate

Leave out the groups draw if the region has no groups, and the ungrouped draw if it has no ungrouped candidates.

```yaml
  Eastern Victoria Region, groups:
    - Liberal / The Nationals
    - Animal Justice Party
    - Unnamed group (PITT, Ant; COXALL, Kate)
  Eastern Victoria Region, ungrouped candidates:
    - SMITH, Jane
    - JONES, Peter
```

### 4.2 Groups

- If the group has a name, write the group's name as it is to appear on the ballot paper.
- If the group has no name, write `Unnamed group` followed by its candidates' names in brackets, in the order the group lodged them, separated by semicolons.

The order of the candidates within a group is not drawn: the group lodges it. It is not part of the draw request.

Group letters (A, B, C and so on) come from the order of the groups draw: position 1 is group A, position 2 is group B, and so on.

### 4.3 Ungrouped candidates

Write each ungrouped candidate as their name only, exactly as it is to appear on the ballot paper. Ungrouped candidates never have a party.

## 5. By-elections

A by-election usually needs a single draw, named for its district, for example `Werribee District`. Write its entries as for any district (sections 2 and 3).

## 6. Examples

Complete examples, written in the style suggested in this guide, are in [`Examples/`](Examples/). Each has the draw request, the published draw file and the draw result, with a ReadMe that goes through the process step by step:

| Example | Draws | What it shows |
| --- | --- | --- |
| [The 2026 Nepean District by-election](Examples/nepean-2026/) | 1 | A by-election. Entries with and without a party. |
| [The 2026 state election](Examples/state-2026/) | 101 | Every district and region, with seven unnamed groups. |
| [The 2022 state election](Examples/state-2022/) | 101 | Two unnamed groups, and a draw with a note. |
| [The 2018 state election](Examples/state-2018/) | 100 | Party names in capitals, as the VEC wrote them in 2018. |
