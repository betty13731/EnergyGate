"""Build the experimental Steampower tree from an exported askpe.tree_schema.

No database connection is made. The optional reference is used only for comparison.
"""

import argparse
import csv
import json
from collections import Counter, defaultdict
from pathlib import Path


FIELDS = ("id", "name", "type", "parent", "sign", "type_id", "type_id_t",
          "doc_id", "koe", "tag", "chart", "kod_1c")

# Decisions for the current standard template. Each entry names the old
# aggregate row and the source branch that represents it in the unified tree.
FLOW_BRANCHES = {
    300005: 100400,
    300006: 100004,
    300008: 100017,
    300010: 100011,
    300011: 100012,
    300012: 100037,
    300013: 100462,
}
TOTAL_ROOT = 300001
INPUT_GROUP = 300002
CONSUMER_GROUP = 300003
PIGMENT_GROUP = 300004
GPP_GROUP = 300007
TSN_LINK = 300009
TSN_SOURCE = 200624
REFERENCE_GROUP = 300014


def read_rows(path, database):
    text = path.read_text(encoding="utf-8-sig")
    records = json.loads(text) if text.lstrip().startswith("[") else [
        json.loads(line) for line in text.splitlines() if line.strip()
    ]
    rows = [dict((field, row[field]) for field in FIELDS)
            for row in records if row.get("database", database) == database]
    if not rows or len({row["id"] for row in rows}) != len(rows):
        raise ValueError(f"Empty or duplicate IDs in {database}")
    return {row["id"]: row for row in rows}


def build_tree(source):
    rows = {key: dict(row) for key, row in source.items()}
    total_ids = {key for key, row in rows.items() if row["doc_id"] == 400000}
    retained = {TOTAL_ROOT, INPUT_GROUP, CONSUMER_GROUP, PIGMENT_GROUP, GPP_GROUP}
    if total_ids != retained | set(FLOW_BRANCHES) | {TSN_LINK}:
        raise ValueError("BalanceTotal rows changed; review the conversion rules")
    if REFERENCE_GROUP in rows:
        raise ValueError("Reference group ID is already occupied")
    children = defaultdict(list)
    for row in source.values():
        children[row["parent"] or 0].append(row["id"])
    for ids in children.values():
        ids.sort()

    def path_to_root(node_id):
        path, seen = [], set()
        while node_id:
            if node_id in seen or node_id not in source:
                raise ValueError(f"Broken source ancestry at {node_id}")
            seen.add(node_id)
            path.append(node_id)
            node_id = source[node_id]["parent"] or 0
        return path

    def leaves(node_id):
        pending, seen, result = [node_id], set(), Counter()
        while pending:
            current = pending.pop()
            if current in seen:
                raise ValueError(f"Cycle in source branch {node_id}")
            seen.add(current)
            row = source[current]
            if row["type"] == "point":
                result[(row["type_id"], row["type_id_t"], row["sign"], row["koe"])] += 1
            else:
                pending.extend(children[current])
        return result

    # The old generation row points into the consumption tree. The matching
    # input branch is selected explicitly and its meter rows must agree.
    generation_link = source[300011]["type_id"]
    if not generation_link or leaves(generation_link) != leaves(FLOW_BRANCHES[300011]):
        raise ValueError("Generation branches no longer match by meter rows")

    for node_id in (TOTAL_ROOT, INPUT_GROUP, CONSUMER_GROUP, PIGMENT_GROUP, GPP_GROUP):
        rows[node_id]["tag"] = "bal"
    rows[TOTAL_ROOT]["type"] = "object"
    rows[PIGMENT_GROUP].update(name="Потребление АО «Пигмент»", type_id=None)
    pigment_source = source[PIGMENT_GROUP]["type_id"]
    if pigment_source not in source:
        raise ValueError("Missing old Pigment total")
    del rows[pigment_source]

    # Replace aggregate links by the source branches. Mark the path to each
    # linked node so a nested input can contribute to its parent total.
    for link_id, branch_id in FLOW_BRANCHES.items():
        link = source[link_id]
        if link_id != 300011 and link["type_id"] != branch_id:
            raise ValueError(f"Link {link_id} changed")
        path = path_to_root(branch_id)
        root = path[-1]
        if source[root]["doc_id"] != 200000:
            raise ValueError(f"Unexpected input root {root}")
        for node_id in path:
            rows[node_id]["tag"] = "ap+"
        rows[root]["parent"] = link["parent"]
        rows[root]["sign"] = link["sign"]
        if link["sign"] is not None:
            rows[root]["koe"] = link["koe"]
        del rows[link_id]
    rows[100012]["name"] = "ЭБ наработка"
    rows[100017]["name"] = "Ввода из ГПП"
    # Красненькое стоит после ГПП в стандартных итогах и входит прямо во «Ввода».
    if rows[100011]["parent"] != 100003:
        raise ValueError("Красненькое больше не входит в ТОСК")
    rows[100011]["parent"] = INPUT_GROUP

    # Attach the remaining consumption roots. Unused input roots stay
    # available under a separate reference group without a sign.
    remaining = [row["id"] for row in source.values()
                 if not row["parent"] and row["id"] in rows
                 and row["id"] not in total_ids]
    unused = []
    for node_id in remaining:
        row = rows[node_id]
        if row["parent"]:
            continue
        if row["doc_id"] == 300000:
            row.update(parent=PIGMENT_GROUP, sign="in")
        elif row["doc_id"] == 200000:
            unused.append(node_id)
        else:
            raise ValueError(f"Unexpected root {node_id}")
    rows[REFERENCE_GROUP] = dict(id=REFERENCE_GROUP, name="Подстанции (справочно)",
                                 type="group", parent=TOTAL_ROOT, sign=None,
                                 type_id=None, type_id_t=None, doc_id=400000,
                                 koe=None, tag=None, chart="N", kod_1c=None)
    for node_id in unused:
        rows[node_id]["parent"] = REFERENCE_GROUP

    # TSN contributes to both consumption and GPP. Keep the original branch
    # and copy it with distinct IDs, preserving the 0.5 coefficients.
    if source[TSN_LINK]["type_id"] != TSN_SOURCE:
        raise ValueError("TSN link changed")
    next_id = max(key for key in source if 100000 <= key < 200000) + 1
    pending, copied = [(TSN_SOURCE, GPP_GROUP)], set()
    while pending:
        old_id, parent = pending.pop()
        if old_id in copied or next_id in rows or next_id >= 200000:
            raise ValueError("Invalid TSN branch or exhausted ID range")
        copied.add(old_id)
        new_id = next_id
        next_id += 1
        row = dict(source[old_id], id=new_id, parent=parent, doc_id=200000)
        if old_id == TSN_SOURCE:
            row.update(sign=source[TSN_LINK]["sign"], koe=source[TSN_LINK]["koe"], tag="bal")
        rows[new_id] = row
        pending.extend((child, new_id) for child in reversed(children[old_id]))
    del rows[TSN_LINK]
    # Keep the standard sibling order in the IDs themselves.
    codes = {100003: 100001, 300007: 100002, 100400: 300005}
    if set(codes.values()) & rows.keys():
        raise ValueError("Unified branch IDs already occupied")
    for row in rows.values():
        row["id"] = codes.get(row["id"], row["id"])
        row["parent"] = codes.get(row["parent"], row["parent"])
    rows = {row["id"]: row for row in rows.values()}
    # Keep both branches under ТОСК in the unified template.
    if rows[100004]["parent"] != 100001:
        raise ValueError("ТЭЦ больше не входит в ТОСК")
    rows[100011]["parent"] = 100001
    validate(rows)
    return rows


def validate(rows):
    roots = [row["id"] for row in rows.values() if not row["parent"]]
    if roots != [TOTAL_ROOT] or rows[TOTAL_ROOT]["type"] != "object":
        raise ValueError(f"Expected one Debalance root, found {roots}")
    for node_id in rows:
        current, seen = node_id, set()
        while current:
            if current in seen or current not in rows:
                raise ValueError(f"Cycle or missing parent at {current}")
            seen.add(current)
            current = rows[current]["parent"] or 0
        if TOTAL_ROOT not in seen:
            raise ValueError(f"Disconnected node {node_id}")


def write_outputs(rows, directory):
    directory.mkdir(parents=True, exist_ok=True)
    ordered = [rows[key] for key in sorted(rows)]
    (directory / "tree_schema.json").write_text(
        json.dumps(ordered, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    with (directory / "tree_schema.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream, delimiter=";")
        writer.writerow(FIELDS)
        for row in ordered:
            writer.writerow([r"\N" if row[field] is None else row[field] for field in FIELDS])
    children = defaultdict(list)
    for row in ordered:
        children[row["parent"] or 0].append(row)
    lines = []

    def visit(row, prefix, last):
        sign = {"in": "+", "out": "−", "spr": "спр."}.get(row["sign"], "")
        details = [str(row["id"])]
        if sign:
            details.append(sign)
        if row["type_id"] is not None:
            details.append(f"ист. {row['type_id']}")
        if row["type_id_t"] is not None:
            details.append(f"ист. т. {row['type_id_t']}")
        if row["koe"] is not None:
            details.append(f"К={row['koe']:g}")
        if row["tag"]:
            details.append(row["tag"])
        lines.append(prefix + ("└─ " if last else "├─ ") + (row["name"] or "Точка")
                     + "  [" + ", ".join(details) + "]")
        branch = children[row["id"]]
        for index, child in enumerate(branch):
            visit(child, prefix + ("   " if last else "│  "), index == len(branch) - 1)

    for root in children[0]:
        visit(root, "", True)
    (directory / "tree_schema.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", type=Path, required=True, help="askpe JSON or JSONL export")
    parser.add_argument("--output-dir", type=Path, required=True)
    parser.add_argument("--reference", type=Path, help="optional askpe1 JSON or JSONL export")
    args = parser.parse_args()
    source = read_rows(args.input, "askpe")
    result = build_tree(source)
    write_outputs(result, args.output_dir)
    (args.output_dir / "askpe.tree_schema.json").write_text(
        json.dumps([source[key] for key in sorted(source)], ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8")
    print(f"Source: {len(source)}; unified: {len(result)}")
    if args.reference:
        reference = read_rows(args.reference, "askpe1")
        differences = []
        for key in sorted(result.keys() | reference.keys()):
            if key not in result or key not in reference:
                differences.append(f"{key}: missing in {'result' if key not in result else 'reference'}")
            else:
                for field in FIELDS:
                    if result[key][field] != reference[key][field]:
                        differences.append(f"{key}.{field}: {result[key][field]!r} != {reference[key][field]!r}")
        (args.output_dir / "comparison.txt").write_text(
            "\n".join(differences) + ("\n" if differences else "Все поля совпадают.\n"),
            encoding="utf-8")
        print(f"Reference: {len(reference)}; differing fields/rows: {len(differences)}")
        if differences:
            raise SystemExit(1)


if __name__ == "__main__":
    main()
