"""Repair edge-only voxel contacts without changing the front projection."""


def bridge(values):
    cells = {(x, y, z): c for x, y, z, c in values}
    front = {}
    for x, y, z in cells:
        front[x, z] = min(y, front.get((x, z), y))
    edits = []
    # Two occupied opposite corners in a 2x2 cross-section share only an edge.
    for x, y, z in sorted(cells):
        for a, b in [(0, 1), (1, 2), (0, 2)]:
            for j in [-1, 1]:
                diag = [x, y, z]
                diag[a] += 1
                diag[b] += j
                if tuple(diag) not in cells:
                    continue
                u, v = diag.copy(), diag.copy()
                u[a] -= 1
                v[b] -= j
                if tuple(u) in cells or tuple(v) in cells:
                    continue
                for i, k, l in (u, v):
                    if (i, l) not in front:
                        continue
                    if k == front[i, l] - 1:
                        cells[i, k, l] = cells[i, k + 1, l]
                        front[i, l] = k
                        edits.append([i, k, l])
                        break
                    if (i, k - 1, l) not in cells:
                        continue
                    cells[i, k, l] = cells[i, k - 1, l]
                    edits.append([i, k, l])
                    break
    return [[*pos, c] for pos, c in cells.items()], edits
