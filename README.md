# Example Randomized Prim Generator in Unity

This repository demonstrates a procedural maze generator based on randomized Prim's algorithm.

The project builds a grid of reusable cell prefabs, marks some cells as blocked, and then carves passages by expanding from a starting cell through a randomized frontier.

![example-prim-rnd](.github/example-prim-rnd.gif)

## About

The goal of this project is to make the algorithm easy to inspect, tweak, and visualize directly in the Unity Inspector.

Features:

- Grid generation with configurable width, height, and cell spacing.
- Random blocked cells with lifted floor height and color feedback.
- Randomized Prim carving driven by a live frontier edge list.
- Optional coroutine step delay so carving can be watched in real time.
- Floor lift-and-slam animation when a cell is carved.
- In-game stats panel showing progress, frontier size, and current cell.
- Custom inspector buttons for both cell prefab setup and generator controls.

## Randomized Prim Algorithm (Concept)

At a high level, the generator does this:

1. Create a grid of cells.
2. Randomly mark some cells as blocked.
3. Pick a valid starting cell.
4. Add its valid neighbors to a frontier list.
5. Repeatedly pick a random frontier edge.
6. If the destination cell has not been carved yet, open the wall between the two cells and mark the new cell as carved.
7. Add the new cell's valid neighbors to the frontier.
8. Continue until the frontier is empty.

## Notes

- The generator only carves through walkable cells.
- If the chosen start is blocked, the script automatically falls back to another walkable cell.
- Blocked cells are excluded from carving and are visually elevated to make them easy to inspect.