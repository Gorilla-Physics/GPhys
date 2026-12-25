import re
import sys
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
CATEGORIES = {"Alien", "Allies", "Black Ops", "Combine", "HECU", "Nextbots", "Race-X", "Xen"}
FACTORY_TYPES = {
    "SpawnRetroBoid": "RetroBoid",
    "SpawnRetroAFlock": "RetroAFlock",
    "SpawnTurret": "Turret",
    "SpawnMiniTurret": "Turret",
    "SpawnSentry": "Turret",
    "SpawnHumanGrunt": "HGrunt",
    "SpawnScientist": "Scientist",
}
PASSIVE = {"Boid", "Bug", "Protozoan", "RetroBoid", "RetroAFlock", "Roach", "XenHair"}


def definitions(source):
    pattern = r'"(?:\\.|[^"\\])*"|/\*[\s\S]*?\*/|//[^\n]*'
    return re.sub(pattern, lambda token: token[0] if token[0].startswith('"') else "", source)


def factory_type(source, factory):
    if factory in FACTORY_TYPES:
        return FACTORY_TYPES[factory]
    header = re.search(rf"\bpublic\s+(\w+)\s+{factory}\s*\([^{{]*?\)\s*{{", source)
    if not header:
        raise ValueError(f"Cannot resolve factory {factory}")
    if header[1] != "GNPC":
        return header[1]
    remaining = source[header.end():]
    boundary = re.search(r"\n {8}(?:public|internal|private|protected)\b", remaining)
    body = remaining[:boundary.start()] if boundary else remaining
    match = re.search(r"(?:AddComponent|GetComponent|Rent)<(\w+)>", body)
    if not match:
        raise ValueError(f"Cannot resolve a component in {factory}")
    return match[1]


def main():
    plugin = ROOT / "GPhys"
    parts = [plugin / "Plugin.cs", *sorted((plugin / "Plugin").rglob("Plugin.*.cs"))]
    source = "\n".join(definitions(path.read_text(encoding="utf-8-sig", errors="replace")) for path in parts)
    registrations = re.findall(
        r"CreateGPhysObject\(\s*([^;,]+),\s*\(pos,\s*rot\)\s*=>\s*(Spawn\w+)\("
        r"[^;]*?NickName\s*=\s*\"([^\"]+)\"\s*,\s*ObjectType\s*=\s*\"([^\"]+)\"",
        source,
    )
    npc_sources = {}
    for path in (ROOT / "GPhys/Types/Objects").rglob("*.cs"):
        code = definitions(path.read_text(encoding="utf-8-sig", errors="replace"))
        for actor, base in re.findall(r"\bclass\s+(\w+)\s*:\s*(\w+)", code):
            npc_sources[actor] = (base, code)

    def classify(actor):
        kind = actor
        action = None
        while kind != "GNPC":
            if kind not in npc_sources:
                raise ValueError(f"{actor} does not resolve to GNPC through {kind}")
            base, code = npc_sources[kind]
            if re.search(r"override\s+\w+\s+(UsePossessedAbility|HitWithPossessedMelee)\(", code):
                action = f"native ({kind})"
            kind = base
        if action:
            return action
        if actor in PASSIVE:
            return "passive"
        raise ValueError(f"{actor} still uses only the generic melee action")

    errors = []
    roster = []
    assets = dict(re.findall(r'\b(\w+)\s*=\s*[^;]*?(?:LoadAsset|PrecacheAsset)<GameObject>\("([^"\n]+)"\)', source))
    for expression, factory, title, category in registrations:
        if category not in CATEGORIES:
            continue
        try:
            actor = factory_type(source, factory)
            action = classify(actor)
            direct = re.search(r'<GameObject>\("([^"]+)"\)', expression)
            names = [assets[name] for name in dict.fromkeys(re.findall(r"\b\w+\b", expression)) if name in assets]
            if direct:
                names.insert(0, direct[1])
            if not names:
                raise ValueError(f"Cannot resolve prefab expression {expression}")
            roster.append((title, actor, action, "|".join(names)))
        except (ValueError, TypeError) as error:
            errors.append(f"{title}: {error}")

    if len(roster) + len(errors) < 80:
        errors.append("The audit did not parse the full built-in roster")
    if errors:
        raise SystemExit("\n".join(errors))
    if "--prefabs" in sys.argv:
        for title, actor, _, assets in roster:
            print("\t".join((title, actor, assets)))
        return
    for title, actor, action, _ in roster:
        print(f"{title}\t{actor}\t{action}")
    print(f"PASS {len(roster)} built-in NPC menu entries across {len({row[1] for row in roster})} actor classes")


if __name__ == "__main__":
    main()
