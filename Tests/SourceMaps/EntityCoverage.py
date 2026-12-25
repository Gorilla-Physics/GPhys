"""Build the Source map coverage checkpoint from the local games and SDK."""
import argparse
from collections import Counter, defaultdict
from pathlib import Path
import re
import struct

from srctools.tokenizer import Token, Tokenizer

from AuditEntities import entity_bytes, sdk_entities

REPO = Path(__file__).resolve().parents[2]
LOADER = REPO / "GPhys/Types/Maps/Source"


def lump(file):
    raw = entity_bytes(file)
    if raw.lstrip().startswith(b'{') and raw.endswith(b'\0'):
        return raw, False
    # One installed demo BSP has CRLF expansion, including before the entity offset.
    data = file.read_bytes()
    start = data.rfind(b'{', 0, data.index(b'"worldspawn"'))
    end = data.index(b'\0', start)
    fixed = data[start:end+1].replace(b'\r\n', b'\n')
    if start < 0 or len(fixed) != struct.unpack_from('<I', data, 12)[0]:
        raise ValueError(f"Bad entity lump in {file}")
    return fixed, True


def class_names(raw, file):
    tokens = Tokenizer(raw.rstrip(b'\0').decode('latin1'), str(file), allow_escapes=False)
    names = set()
    inside = False
    key = name = None
    for tok, value in tokens:
        if tok is Token.NEWLINE:
            continue
        if tok is Token.BRACE_OPEN and not inside:
            inside = True
        elif tok is Token.STRING and inside:
            if key is None:
                key = value.lower()
            else:
                if key == 'classname':
                    name = value.lower()
                key = None
        elif tok is Token.BRACE_CLOSE and inside and key is None and name:
            names.add(name)
            inside, name = False, None
        else:
            raise ValueError(f"Unexpected token {tok} {value!r} in {file}")
    if inside or 'worldspawn' not in names:
        raise ValueError(f"Incomplete entity lump in {file}")
    return names


def inventory(root):
    maps = defaultdict(list)
    excluded, repaired = [], []
    for mod in ('hl2', 'episodic', 'ep2'):
        files = sorted((root / mod / 'maps').rglob('*.bsp'))
        if not files:
            raise FileNotFoundError(root / mod / 'maps')
        for file in files:
            path = file.relative_to(root).as_posix()
            if not file.stat().st_size:
                excluded.append(path)
                continue
            raw, changed = lump(file)
            if changed:
                repaired.append(path)
            for name in class_names(raw, path):
                maps[name].append(path)
    return maps, excluded, repaired


def registrations(sdk):
    by_name = {}
    for name, ref in sdk_entities(sdk):
        file = ref.split(' (')[0].removeprefix('src/game/')
        if not file.startswith(('server/tf/', 'shared/tf/', 'client/tf/', 'server/hl1/')):
            by_name.setdefault(name.lower(), file)
    if not by_name:
        raise ValueError(f"No SDK registrations in {sdk}")
    if (sdk / "src/utils/vbsp/map.cpp").is_file():
        by_name.setdefault("info_ladder", "utils/vbsp/map.cpp (compiled marker)")
    return by_name


def descriptions():
    rows = {}

    def group(names, behavior, status="partial", changed="—"):
        for name in names.split():
            if name in rows:
                raise ValueError(f"Duplicate review of {name}")
            rows[name] = (behavior, status, changed)

    group("worldspawn", "BSP world, sky, materials and physics", changed="Face flags, detail props, overlay clipping, collision masks and water")
    group("info_player_start", "Selects and grounds the player spawn", changed="Tests player hull clearance")
    group("info_target info_teleport_destination", "Named transform for target lookup", "works")
    group("info_landmark", "Named transition anchor")
    group("sky_camera", "Separate sky geometry and scaled camera", "works")
    group("light light_spot light_environment light_dynamic", "Baked styles and selected runtime lights")
    group("ambient_generic", "Plays mounted audio through map I/O")
    group("env_tonemap_controller", "Exposure, bloom inputs and HDR controller")
    group("env_fog_controller", "Applies fog parameters")
    group("env_global", "Named global states and counters", changed="Drives citizen and police classification")
    group("env_microphone", "Map sound routing and selected gameplay noises. Not a global soundent list", changed="Target and owner filters, smoothing, outputs, speaker DSP and swallow")
    group("env_soundscape", "Mounted sounds and room/player DSP. Unity attenuation, no PVS or soundmixer", changed="Audibility, OnPlay, positions, nesting, random and looping layers")
    group("env_soundscape_proxy", "Uses main script and local positions", changed="Own radius and activation, template binding")
    group("env_soundscape_triggerable trigger_soundscape", "Server selection and trigger touch stack", changed="Enable inputs, OnPlay and previous trigger restoration")
    group("shadow_control", "Simple projected masks for map NPCs and dynamic props, no model silhouettes", changed="Color, direction, angles, cast distance, per-entity and global enable")
    group("point_spotlight", "Beam and optional endpoint light. No halo proxy", changed="Beam clipping, width and LightOn/LightOff outputs")
    group("infodecal", "Project onto nearby map meshes. Static prop and sky receivers incomplete", changed="GPhys decal clipping, material scale, lightmaps and named activation")
    group("env_sprite env_sprite_oriented", "Mounted texture on billboard or fixed quad. No glow occlusion", changed="Visibility, scale, rate and animated frames")
    group("move_rope keyframe_rope", "GPhys rope between named endpoints", changed="Linked cables, slack, scroll, force and detach")
    group("env_beam env_laser", "Noisy LineRenderer beams on the authored sprite with damage ticks, touch outputs and strikes. BEAM_RING, decals and shade flags are not modeled", changed="Start flags, taper, noise clamp, refire timing, zap areas, TouchType and filters, laser tracing, blocking and damage")
    group("env_steam env_steamjet", "Particle jet through HL2FXLibrary with key inputs. No looping audio or animated sprite frames", changed="InitialState, TurnOn, TurnOff, Toggle, JetLength, Speed, SpreadSpeed and Rate")
    group("env_lightglow", "Camera facing additive glow quad with distance fade and directional side. No bloom proxy", changed="Fade bands, HDR tint, distance scale, Color input and facing")
    group("func_lod", "Hides the renderer past DisappearDist and clears collision for a nonzero Solid key", changed="DisappearDist and Solid")
    group("env_ar2explosion", "Dust burst through HL2FXLibrary. Fixed particle material and no custom material key", changed="Explode input and repeat use")
    group("env_fire", "Burning area with heat growth, spread, damage and fuel", changed="Spawn flags, start disabled, drop trace, inputs, outputs, heat and ignitionpoint, burn damage, breakables, fuel and removal")
    group("env_explosion", "Blast with origin trace, scorch decal, effects and radius damage", changed="Spawn flags, radius falloff, line of sight, water and armor rules, breakables, prop push and removal")
    group("env_physexplosion", "Physics blast on moving props and physboxes. Player push only with PUSH_PLAYER, view punch not modeled", changed="Magnitude, radius, radial squash, inner radius line of sight, name and class filters, breakables and OnPushedPlayer")
    group("env_physimpact env_shake env_fade", "Forwards selected inputs through the legacy effects bridge")
    group("env_spark", "Timed sparks with DoSpark sound, glow sprite and OnSpark. Uses HL2FXLibrary and a constant-brightness glow billboard", changed="Spawn flags, MaxDelay, Magnitude, TrailLength, inputs, directional and glow")
    group("env_message", "Fires output without displaying message", "fake")
    group("env_headcrabcanister func_combine_ball_spawner point_combine_ball_launcher", "Fires output without launching the projectile", "fake")
    group("logic_achievement", "Fires OnFired with an event id while enabled. No platform achievement api", changed="Enable, Disable, Toggle and empty id guard")
    group("logic_autosave logic_active_autosave trigger_autosave", "Tracks save requests, health thresholds and dangerous timers. GPhys keeps no save state", changed="Save, SaveDangerous, thresholds, active autosave arming, trigger touch and removal")
    group("env_smokestack func_smokevolume func_dustmotes func_dustcloud env_dustpuff env_gunfire", "Particle effects through HL2FXLibrary with key inputs and toggles. No looping audio on smokestack and no smoke volume mesh clip", changed="Emission rates, colors, sizes, dust motes, dust cloud, dust puff, gunfire and muzzle flashes")
    group("water_lod_control env_zoom color_correction env_hudhint game_text env_speaker logic_collision_pair", "State only for water lod, zoom, color correction, hints, game text and speaker concepts: values and timers track map I/O, no camera fov, water shading, color grading or HUD consumes them; env_speaker plays concept names as sound and has no response rules; logic_collision_pair toggles real physics collisions", changed="Water lod, zoom, color correction, HUD hint, game text, env_speaker and logic_collision_pair")
    group("phys_constraint phys_hinge phys_ballsocket phys_slideconstraint phys_lengthconstraint phys_pulleyconstraint phys_ragdollconstraint phys_constraintsystem", "Unity joints from named attach entities with break limits, toggles, velocity and friction inputs. Anchors, pulley halves and solver iteration counts are approximated", changed="Joint kinds, limits, start inactive, no connect, system members, TurnOn, TurnOff, Break, OnBreak and missing entity removal")
    group("env_sun", "Sun direction, size, overlay and color state. No sky sprite or glow overlay draw", changed="Target direction, use_angles, materials, overlay size, HDR scale, TurnOn, TurnOff and SetColor")
    group("func_areaportal func_areaportalwindow func_occluder", "Portal and occluder state plus areaportalwindow material fade. No PVS or occluder culling", changed="Portal numbers, StartOpen and StartActive, open, close, toggle, turn inputs, window fade distances and translucency limit")
    group("point_tesla", "Spline beam arcs on the authored material with endpoint sparks. No client splash decal or looping audio", changed="Keys, random sphere arcs, material, TurnOn, TurnOff and DoSpark")
    group("ai_speechfilter", "Accepts settings without applying them", "fake")
    group("point_template env_entity_maker", "Clones groups, fixes internal names and fires outputs")
    group("logic_auto", "Fires map startup outputs", "works")
    group("logic_relay math_counter", "Dispatches configured outputs and values", "works")
    group("logic_timer logic_compare logic_case logic_branch logic_branch_listener math_colorblend math_remap", "Map logic with value and output dispatch")
    group("point_teleport point_hurt", "Targeted teleport or damage via I/O")
    group("material_modify_control env_texturetoggle", "Material input and frame controls")
    group("logic_playerproxy", "Player state queries and outputs")
    group("logic_choreographed_scene", "Scene playback and timed outputs")
    group("scripted_sequence", "Reserves, moves and releases an NPC")
    group("point_viewcontrol", "Temporarily mounts the player view and follows camera points")
    group("prop_physics prop_physics_override", "Model, convex hulls and rigidbody", changed="Collision groups, surface density and submerged volume forces")
    group("prop_dynamic prop_dynamic_override", "Studio model, hull and visibility controls, SetAnimation with moving collision", changed="Solid and collision filtering, animated collision")
    group("prop_ragdoll", "Studio prop without full articulated physics")
    group("cycler cycler_actor generic_actor", "Model rendering without actor AI")
    group("func_clip_vphysics func_brush", "Brush rendering or collision according to flags", changed="Solidity and collision masks")
    group("func_illusionary", "Non-solid visible brush", "works", "Excluded from hull generation")
    group("func_breakable func_breakable_surf func_physbox", "Brush with break or physics handling", changed="Collision and material filtering")
    group("func_door func_door_rotating prop_door_rotating", "Door motion, collisions and blocking", changed="Origin handling and obstruction check")
    group("func_useableladder info_ladder func_ladderendpoint", "Climb region and endpoints", changed="GPhys ladder integration and dismount nodes")
    group("info_ladder_dismount", "Ladder exit markers for func_useableladder", changed="Node search, target filter and facing dismount exit")
    group("func_button func_movelinear func_rot_button momentary_rot_button func_train func_platrot func_rotating func_wall_toggle", "Generic brush or mover controls")
    group("func_tracktrain", "Track movement and speed inputs")
    group("trigger_multiple trigger_once", "Touch filtering and outputs", "works", "Player and NPC masks")
    group("trigger_changelevel trigger_transition", "Transition and landmark dispatch")
    group("trigger_push trigger_remove trigger_look trigger_wind trigger_physics_trap trigger_hurt trigger_teleport trigger_weapon_strip", "Trigger volume with selected touch actions")
    group("filter_activator_class filter_activator_name filter_multi filter_damage_type", "Activator or damage filtering")
    group("path_corner", "Linked waypoints with waits, speed, activity and pass outputs", "works", "Shared path motor, live relinking and strider movement")
    group("path_track", "Linked track, direction, speed and leading", changed="Explicit and breakable orders, through speed and pass outputs")
    group("ai_relationship", "Disposition and priority rules", changed="Default matrix, ordered overrides, radius and reciprocal rules")
    group("ai_script_conditions", "Polls actor, visibility, range and timeout conditions")
    group("aiscripted_schedule", "Resolves actors and runs selected schedules", changed="Native path motor for walking and running routes")
    group("npc_maker npc_antlion_template_maker npc_template_maker", "Spawns through map NPC factory with live limits and outputs")
    group("info_npc_spawn_destination", "Named maker destination")
    group("npc_bullseye bullseye_strider_focus", "Invisible dummy target NPC with damage flags, targeting cone and death cleanup", changed="Health, minangle/mindist gate, Targeted/Released inputs and combine ball or timed removal")
    group("info_hint", "Group lookup and enable inputs")
    group("info_node info_node_hint", "Authored ground positions on the NPC mesh", changed="Human hull drop and map node installation")
    group("npc_heli_avoidsphere npc_heli_avoidbox", "Steers autonomous attack helicopters around authored spheres and brush bounds", changed="Two-second avoidance, hull clearance and below flags")
    group("npc_heli_nobomb", "Suppresses bomb release inside the oriented brush bounds", "works", "Bounds checked at the bomb mount")
    group("info_darknessmode_lightsource", "Alyx uses authored lights to see lit targets and silhouettes in darkness mode. Flare and fire registrations remain", changed="Radius, LOS, flashlight and enable state")
    group("hammer_updateignorelist", "Consumed only by the Hammer map update command in the SDK", "works", "Editor-only, no runtime behavior")
    group("point_bugbait", "Senses authoritative thrown and squeezed bugbait with flags and OnBaited", "works", "Bugbait sensor and suppression")
    group("point_antlion_repellant", "Enabled radius excludes antlion move and jump destinations", "works", "Goal and leap validation")
    group("filter_combineball_type", "Filters real combine balls and excludes NPC AR2 fire. Map launcher and held-ball state producers are incomplete", changed="Ball state and ownership test")
    group("filter_enemy", "Live NPC enemy filter with name, acquisition and retention radii and squad saturation. Damage filter caller differs", changed="Relationship gate and I/O caller propagation")
    group("logic_navigation", "Nav Ignore filters the initial bake, moving prop obstacles and scanner/manhack path casts. Runtime static rebake is unavailable", changed="StartOn, live inputs, late targets and removal")
    group("ai_sound", "Positional AI hearing events with GPhys danger reactions and microphone integration. Other senses are incomplete", changed="Input volume, context, proxy, duration and NPC hearing outputs")
    group("npc_enemyfinder", "Non-solid finder uses map relationships and alerts its squad. Vehicle sight and freepass behavior remain", changed="Range, FOV, LOS, memory and acquisition outputs")
    group("npc_enemyfinder_combinecannon", "Finder with snap position, temporary player-only wide FOV and cannon target sharing", changed="Cannon search rules and timed input")
    group("info_node_link", "Authored node IDs restrict ground paths and flight segments. No per-hull link capabilities", changed="TurnOn/TurnOff and closed-link access exceptions")
    group("info_node_link_controller", "Axis-aligned route restriction. Uses segment checks instead of Source graph edge generation", changed="TurnOn/TurnOff, SetAllowed and SetInvert")
    group("info_radial_link_controller", "Sleeping parent makes nearby routes temporarily restricted. No per-edge stale state", changed="Parent sleep and movement threshold")
    group("info_node_air info_node_air_hint", "Authored air waypoints and air hint lookup", changed="PathFinder air graph, manhack routing and strider routes over the .ain graph")
    group("info_node_climb", "Climb anchors without ladder link generation", changed="Installed typed climb nodes")
    group("ai_goal_assault assault_assaultpoint assault_rallypoint", "Map-controlled rally and assault steps", changed="Assault chains, timeout and clear rules, duplicate choice, rally locks and diversion")
    group("ai_goal_follow", "Formation range follow with actor updates and companion squads", changed="Goal lifecycle, player fallback, formation slots, spawn pickup and enemy suspension")
    group("ai_goal_lead ai_goal_lead_weapon ai_goal_standoff ai_goal_actbusy ai_goal_actbusy_queue ai_goal_police ai_battle_line ai_changehintgroup ai_ally_manager ai_npc_eventresponsesystem ai_citizen_response_system", "Acknowledges goal inputs without running behavior", "fake")
    group("item_suit", "Collectible HEV suit with pickup output", "works")
    group("item_suitcharger item_healthcharger", "Use-driven charging and remaining capacity")
    group("item_item_crate item_ammo_crate item_dynamic_resupply", "Models and physics props; dynamic resupply spawns as a health vial pickup. Crates have no use interaction or cache outputs", changed="Marked crate interaction as not implemented")
    room = (LOADER / 'SourceRoom.cs').read_text(encoding='utf-8-sig')
    for name, spawn in re.findall(r'"(npc_\w+)"\s*=>\s*([^\n]+)', room):
        method = re.search(r'plugin\.(Spawn\w+)', spawn)
        change = "Target relationship gate and shared path routing"
        if name in {'npc_combinedropship', 'npc_combinegunship', 'npc_helicopter'}:
            change = "Map track takes precedence over autonomous flight"
        elif name in {'npc_cscanner', 'npc_clawscanner'}:
            change = "Air corners, inspection and escort targeting"
        elif name == 'npc_strider':
            change = "Off-mesh corner and node graph walking at HL2 walk speed, posture, target and speed inputs"
        group(name, f"GPhys {method.group(1)}" if method else "GPhys NPC selected by model or flags", changed=change)
    pickups = (LOADER / 'SourcePickupIO.cs').read_text(encoding='utf-8-sig')
    for name in set(re.findall(r'"((?:item|weapon)_\w+)"', pickups)) - rows.keys():
        group(name, "Model and pickup handling through SourcePickupIO")
    group("point_anglesensor point_velocitysensor point_angularvelocitysensor", "Facing cone with hold time, axis speed, and spin thresholds with fire interval", "works", "New sensor logic and outputs")
    group("logic_measure_movement", "Copies target motion relative to a reference onto another entity with scale", "works", "New port")
    group("logic_scene_list_manager", "Starts the next scene in the list and shuts older ones down, nested lists included", "works", "New port")
    group("info_constraint_anchor", "Constraint attach point with parent body lookup and mass scale", "works", "New port")
    group("info_target_gunshipcrash info_target_helicopter_crash", "Crash point for a dying gunship or helicopter. Flight to it is only compile checked", changed="Crash target lookup and flight")
    group("info_apc_missile_hint", "Guides APC missiles inside its box toward the enemy", "works", "Used by prop_vehicle_apc missiles")
    group("point_flesh_effect_target", "Drives the flesh glow radius. No see-through Alyx material", changed="New radius logic")
    group("func_tank func_tankairboatgun func_tankrocket func_tankmortar func_tank_combine_cannon", "Tracking, ranges, NPC and player gunners, bullets, rockets, mortar and cannon beam. Held weapon is not holstered, no metrocop lines, cannon particles approximated", changed="New tank port")
    group("func_tanktrain", "Track train with health that only explosives hurt", "works", "Shares func_tracktrain movement")
    group("npc_sniper info_snipertarget", "Paint, sweep, decoys, bullets and corpse. Other NPCs cannot target it, glint approximated, sweep groups and decoys not fixture tested", changed="New sniper port")
    group("npc_furniture monster_generic npc_puppet", "Animated scripted models and bone following. No walking or face flexes", changed="New skeletal model NPCs")
    group("npc_grenade_frag grenade_helicopter", "Fuse, bounce, radius damage, duds and hand pickup. Player damage is local to the acting client", changed="New grenade port")
    group("env_flare", "Launch, burn, light, bounce and scale. Smoke trail approximated", changed="New flare port")
    group("env_alyxemp", "Beam, charge and discharge at the target. Particles approximated", changed="New EMP port")
    group("npc_launcher", "Homing and path following missiles with launch delay. Smoke approximated", changed="New launcher port")
    group("combine_mine", "Spawns the GPhys hopper mine with map keys, inputs and OnPulledUp. No citizen skin swap, mine inhibit hints ignored", changed="Real mine instead of a prop")
    group("npc_hunter_maker", "Summons free hunters before making new ones. Only compile checked, fixtures have no hunter", changed="New maker rules")
    group("npc_vehicledriver npc_apcdriver", "Spline driving over path_track, speed inputs, gun and rockets, carried and memory rules. Only drives the APC", changed="New driver port")
    group("npc_cranedriver phys_magnet", "Crane pickup and drop orders, metal objects welded to the magnet. Combat drops not fixture tested, magnet mass capped at ten tons", changed="New crane, driver and magnet")
    group("prop_vehicle_apc", "Wheels, health, gun, homing missiles, damage smoke, death volley and gibs. NPC driven only, gearbox simplified, wheel dust not light tinted", changed="New APC port")
    group("prop_vehicle_crane", "Turning, extending and lowering arm with a magnet on a cable. NPC driven only, cable is a spring joint", changed="New crane port")
    group("npc_advisor", "Included model animations, levitation, staging, warning, throw, impact damage and light. Beam and object charge particles approximated", changed="New advisor port")
    group("phys_ragdollmagnet", "Radius and bar magnets, named targets, enable/disable and the SDK pull on death ragdolls, scaled by an 85 kg body instead of each model's own mass", changed="New physics behavior")
    group("phys_thruster phys_torque", "Start state, force/torque/local/mass flags, offset, force time, activate, deactivate and scale", status="works", changed="New physics behavior")
    group("phys_motor", "Hinge, axis, speed, spin up, inertia factor and SDK load compensation. Local axis flag not modeled", changed="New physics behavior")
    group("phys_keepupright", "Per tick angular limit, start state, inputs and the coast crane case", status="works", changed="New physics behavior")
    group("phys_spring", "Constant, length, damping, relative damping, only stretch flag and inputs through an implicit solver step", changed="New physics behavior")
    group("phys_convert", "Brushes and props become physics bodies with swap model, mass override, asleep and debris flags. Concave shapes turn convex", changed="New physics behavior")
    group("info_mass_center", "Moves the target body's center of mass, then removes itself", status="works", changed="New physics behavior")
    group("point_enable_motion_fixup", "Parent snaps to the authored pose when its motion is enabled", status="works", changed="New physics behavior")
    group("info_particle_system", "Reads and simulates the game's own .pcf files, start/stop and control points. Own random and noise tables, some blend modes and rare operators approximated or missing, effects in the 3D sky draw at room scale", changed="New particle system")
    group("script_intro", "Two camera shots, all ten blend modes, fades and zoom on a big screen, blended over the live view after handoff. The full d1_trainstation_01 playthrough passes in the fixture, not checked in a headset", changed="New, playthrough passes in the fixture")
    group("physics_cannister", "Thrust, torque, fuel, steam jet, gas sound, damage rules, gravity gun launch and explosion. No model gibs", changed="New physics behavior")
    group("trigger_vphysics_motion", "Gravity, drag, speed and spin limits and scales, linear force, timed limits, particle trail and the player jump lock. Drag uses bounding box area", changed="New physics behavior")
    group("trigger_playermovement", "Auto duck on desktop. VR has no crouch to force, and the auto movement flag has no gorilla equivalent", changed="New trigger behavior")
    group("trigger_waterydeath", "SDK damage ramp, twelve animated leeches and both loops. Leeches do not fade in", changed="New trigger behavior")
    group("trigger_serverragdoll", "No switch needed: every GPhys death ragdoll is already a real physics body that triggers can see", changed="New trigger behavior")
    group("trigger_weapon_dissolve", "Conduit beams, one weapon at a time, gravity gun charging and outputs. No super gravity gun exists to hand back", changed="New trigger behavior")
    group("func_vehicleclip", "Contacts only for vehicles, enable and disable. Checked with synthetic bodies, not in a live drive", changed="New trigger behavior")
    group("point_playermoveconstraint", "Radius, ring slowdown and break output. In VR the outward arm speed is capped instead", changed="New trigger behavior")
    return rows


def report(root, sdk, output):
    maps, skipped, repaired = inventory(root)
    sources = registrations(sdk)
    review = descriptions()
    totals = Counter()
    lines = []
    for name in sorted(maps, key=lambda n: (-len(maps[n]), n)):
        default = ("Imported model only", "partial", "—") if name.startswith("prop_") else (
            "No class-specific behavior beyond generic map binding", "missing", "—")
        behavior, status, change = review.get(name, default)
        totals[status] += 1
        source = sources.get(name)
        reference = f"`{source}`" if source else "No direct registration found"
        lines.append(f"| `{name}` | {len(maps[name])} | {reference} | {behavior} | {status} | {change} |")
    intro = [
        "# Source entity coverage", "",
        f"Reviewed {len(lines)} classes across {len(maps['worldspawn'])} BSPs. Each map counts once per class.",
        "Regenerate with `python Tests/SourceMaps/EntityCoverage.py --game <Half-Life-2> --sdk <source-sdk-2013>`.",
        "Counts use srctools on entity lumps only. SDK paths are relative to `src/game` and identify a direct registration.",
        "Statuses reflect the behavior listed, based on code review and the cases in SOURCE_MAPS_PROGRESS.md.",
        "Works covers the stated behavior. Partial means gaps remain. Missing means no dedicated runtime behavior was identified. Fake means accepted inputs with no corresponding action.",
        "",
        ", ".join(f"{totals[k]} {k}" for k in ('works', 'partial', 'missing', 'fake')) + ".", "",
    ]
    if skipped:
        intro += ["Empty files excluded from counts — " + ", ".join(skipped) + ".", ""]
    if repaired:
        intro += ["Read with in-memory CRLF recovery and a lump length check — " + ", ".join(repaired) + ".", ""]
    intro += ["| Class | Maps | SDK file | GPhys behavior | Status | Changes in this pass |",
              "| --- | ---: | --- | --- | --- | --- |"]
    output.write_text("\n".join(intro + lines) + "\n", encoding="utf-8")
    print(intro[2], dict(totals))
    print("Unresolved registrations", sorted(maps.keys() - sources.keys()))


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--game", type=Path, required=True)
    cli.add_argument("--sdk", type=Path, required=True)
    cli.add_argument("--output", type=Path, default=REPO / "GPhys/DevInfo/SOURCE_ENTITY_COVERAGE.md")
    args = cli.parse_args()
    report(args.game, args.sdk, args.output)
