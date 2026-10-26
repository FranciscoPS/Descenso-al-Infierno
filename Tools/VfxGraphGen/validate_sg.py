"""Structural validation of a generated .shadergraph: every reference resolves, slots/edges consistent."""
import sys, json, re
def load(path):
    raw = open(path, encoding="utf-8").read()
    chunks = [c for c in re.split(r"\n\n(?=\{)", raw) if c.strip()]
    objs = [json.loads(c) for c in chunks]
    return objs
def main(path):
    objs = load(path)
    g = objs[0]
    assert g["m_Type"].endswith("GraphData"), "first object must be GraphData"
    byid = {o["m_ObjectId"]: o for o in objs}
    assert len(byid) == len(objs), "duplicate object ids"
    errs = []
    def ref(i, what):
        if i not in byid: errs.append(f"missing {what}: {i}")
        return byid.get(i)
    props = [ref(p["m_Id"], "property") for p in g["m_Properties"]]
    nodes = [ref(n["m_Id"], "node") for n in g["m_Nodes"]]
    for grp in g["m_GroupDatas"]: ref(grp["m_Id"], "group")
    for nt in g["m_StickyNoteDatas"]: ref(nt["m_Id"], "note")
    cat = ref(g["m_CategoryData"][0]["m_Id"], "category")
    assert [c["m_Id"] for c in cat["m_ChildObjectList"]] == [p["m_Id"] for p in g["m_Properties"]], "category/property mismatch"
    tgt = ref(g["m_ActiveTargets"][0]["m_Id"], "target"); ref(tgt["m_ActiveSubTarget"]["m_Id"], "subtarget")
    node_slots = {}
    for n in nodes:
        if n is None: continue
        ids = set()
        for s in n["m_Slots"]:
            so = ref(s["m_Id"], f"slot of {n['m_Name']}")
            if so is None: continue
            if so["m_Id"] in ids: errs.append(f"dup slot id {so['m_Id']} in {n['m_Name']}")
            ids.add(so["m_Id"]); node_slots.setdefault(n["m_ObjectId"], {})[so["m_Id"]] = so
        if n["m_Type"].endswith("PropertyNode"):
            ref(n["m_Property"]["m_Id"], "property of PropertyNode")
        if n["m_Group"]["m_Id"]:
            ref(n["m_Group"]["m_Id"], "group of node")
    for e in g["m_Edges"]:
        on, os_ = e["m_OutputSlot"]["m_Node"]["m_Id"], e["m_OutputSlot"]["m_SlotId"]
        inn, ins = e["m_InputSlot"]["m_Node"]["m_Id"], e["m_InputSlot"]["m_SlotId"]
        if on not in node_slots or os_ not in node_slots[on]: errs.append(f"edge from unknown slot {on}:{os_}"); continue
        if inn not in node_slots or ins not in node_slots[inn]: errs.append(f"edge to unknown slot {inn}:{ins}"); continue
        if node_slots[on][os_]["m_SlotType"] != 1: errs.append("edge source is not an output slot")
        if node_slots[inn][ins]["m_SlotType"] != 0: errs.append("edge target is not an input slot")
    # every block referenced by contexts exists and is a BlockNode
    for ctx in ("m_VertexContext", "m_FragmentContext"):
        for b in g[ctx]["m_Blocks"]:
            bn = ref(b["m_Id"], "block")
            if bn and not bn["m_Type"].endswith("BlockNode"): errs.append("context block is not a BlockNode")
    # unreferenced objects
    referenced = set(re.findall(r'"m_Id": "([0-9a-f]{32})"', open(path).read()))
    referenced.add(g["m_ObjectId"])
    for o in objs:
        if o["m_ObjectId"] not in referenced: errs.append(f"orphan object {o['m_Type']} {o['m_ObjectId']}")
    inputs_connected = sum(1 for e in g["m_Edges"])
    print(f"{path.split('/')[-1]}: {len(nodes)} nodes, {len(props)} props, {inputs_connected} edges, {len(objs)} objects -> {'OK' if not errs else 'ERRORS'}")
    for e in errs[:20]: print("   ", e)
    return not errs
if __name__ == "__main__":
    ok = all(main(p) for p in sys.argv[1:])
    sys.exit(0 if ok else 1)
