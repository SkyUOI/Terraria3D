"""Declarative 3D hairstyle specifications for vanilla Terraria 1.4.6.2 (IDs 1..228).

Every entry was visually audited against ``vanilla-resource/Images/Player_Hair_{id}.png``
frame 0 composited over ``Player_0_0.png`` (head), ``Player_0_1/2.png`` (eyes), and
torso layers. Shared contract between offline Blender sculpting
(``scripts/build_hair_models.py``) and QA tests.
"""

from __future__ import annotations

from collections import Counter
from dataclasses import dataclass

ARCHETYPES = (
    "handcrafted_default",  # #1: exported directly from character.blend Head_Hair
    "bald",  # #16: 0 voxels
    "short_cap",  # buzz, crew, tight short cuts
    "classic_layered",  # classic medium/layered/messy/bob cuts
    "balding_ring",  # exposed crown scalp + side/back ring or tiny center tuft
    "mohawk_crest",  # narrow X central ridge with shaved/exposed sides
    "pompadour_flattop",  # sculpted front overhang / flat-top / tall cylinder
    "ponytail",  # skull cap + centered tapered cylindrical back ponytail
    "single_bun",  # skull cap + centered spherical back or top bun
    "twin_buns_pigtails",  # mirror-symmetric +/-X side buns or twin pigtails
    "spiky_radial",  # 3D radial anime spikes/tufts
    "afro_curly",  # volumetric 3D bumpy spheroid cloud
    "long_flowing",  # curved U-shaped back curtain clearing torso/arms + side locks
    "braid_dreads",  # woven back/front-shoulder braids or grooved dreads
)

FACIAL_HAIRS = (
    "none",
    "mustache",  # upper-lip handlebar/curled mustache
    "goatee",  # narrow chin tuft
    "short_beard",  # close-cropped jaw + chin beard
    "full_beard",  # thick full jaw + chin beard
    "long_beard",  # long dwarf/wizard chest-draping beard
    "mask_beard",  # full face-covering wrap/beard with eye slit (#217..#220)
)

SIDE_BRAIDS = ("none", "right", "left", "both")

EYE_COVER_IDS = frozenset({171, 177, 178, 179})


@dataclass(frozen=True)
class HairSpec:
    hair_id: int
    archetype: str
    facial_hair: str = "none"
    eye_cover: bool = False
    width_scale: float = 1.0
    tail_width: int = 4
    twin_offset_x: int = 5
    side_braid: str = "none"
    notes: str = ""


_RAW_SPECS: tuple[HairSpec, ...] = (
    # --- 1..30 ---
    HairSpec(
        1,
        "handcrafted_default",
        notes="Default handcrafted spiky messy hair from character.blend",
    ),
    HairSpec(2, "short_cap", width_scale=0.95, notes="Short neat textured crop"),
    HairSpec(
        3,
        "classic_layered",
        facial_hair="long_beard",
        notes="Swept hair with front tuft and long pointed beard",
    ),
    HairSpec(
        4,
        "pompadour_flattop",
        width_scale=0.95,
        notes="Sharp flat-top wing jutting front and back",
    ),
    HairSpec(5, "classic_layered", notes="Side-swept medium emo bangs"),
    HairSpec(
        6,
        "ponytail",
        tail_width=4,
        notes="Classic bangs with short thick back ponytail",
    ),
    HairSpec(7, "braid_dreads", tail_width=3, notes="Single long segmented back braid"),
    HairSpec(8, "short_cap", width_scale=0.95, notes="Clean-cut short neat crop"),
    HairSpec(
        9,
        "pompadour_flattop",
        width_scale=1.05,
        notes="Large rounded forward-swept pompadour",
    ),
    HairSpec(10, "ponytail", tail_width=3, notes="Medium-high arched back ponytail"),
    HairSpec(
        11,
        "pompadour_flattop",
        width_scale=1.10,
        notes="Huge overhanging rockabilly pompadour",
    ),
    HairSpec(
        12,
        "twin_buns_pigtails",
        tail_width=4,
        twin_offset_x=5,
        notes="High twin side space buns",
    ),
    HairSpec(
        13,
        "classic_layered",
        width_scale=1.05,
        notes="Shaggy mid-length messy layered hair",
    ),
    HairSpec(
        14,
        "spiky_radial",
        width_scale=1.05,
        notes="Tousled spiky short-medium anime tufts",
    ),
    HairSpec(
        15,
        "classic_layered",
        width_scale=0.95,
        notes="Short hair with upturned front cowlick",
    ),
    HairSpec(16, "bald", notes="Completely bald (0 voxels)"),
    HairSpec(17, "afro_curly", width_scale=1.25, notes="Classic large rounded afro"),
    HairSpec(
        18,
        "classic_layered",
        facial_hair="long_beard",
        notes="Combed medium hair with long rounded dwarf beard",
    ),
    HairSpec(19, "ponytail", tail_width=3, notes="Low relaxed back ponytail"),
    HairSpec(
        20, "classic_layered", notes="Swept-back short-medium cut with rear taper"
    ),
    HairSpec(
        21, "spiky_radial", width_scale=1.05, notes="Swept-back spiky layered tufts"
    ),
    HairSpec(
        22, "single_bun", tail_width=4, notes="Neat medium hair with centered back bun"
    ),
    HairSpec(23, "ponytail", tail_width=4, notes="Full high-back ponytail"),
    HairSpec(
        24, "spiky_radial", width_scale=1.20, notes="Dramatic radial anime spikes"
    ),
    HairSpec(25, "classic_layered", notes="Rounded flared chin-length bob"),
    HairSpec(
        26,
        "twin_buns_pigtails",
        tail_width=4,
        twin_offset_x=5,
        notes="Twin side ear buns",
    ),
    HairSpec(27, "ponytail", tail_width=3, notes="Perky horizontal back ponytail"),
    HairSpec(28, "braid_dreads", tail_width=3, notes="Low diagonal woven back braid"),
    HairSpec(
        29,
        "pompadour_flattop",
        width_scale=0.95,
        notes="High sculpted front wave quiff",
    ),
    HairSpec(30, "ponytail", tail_width=4, notes="High arcing waterfall ponytail"),
    # --- 31..60 ---
    HairSpec(
        31,
        "classic_layered",
        width_scale=1.05,
        notes="Voluminous combed-back tall wavy hair",
    ),
    HairSpec(
        32, "spiky_radial", width_scale=1.05, notes="Upward spiky punk crown tufts"
    ),
    HairSpec(
        33,
        "twin_buns_pigtails",
        tail_width=3,
        twin_offset_x=5,
        notes="Classic twin side pigtails",
    ),
    HairSpec(34, "braid_dreads", tail_width=4, notes="Short textured braided bob"),
    HairSpec(35, "single_bun", tail_width=4, notes="Messy high top-back bun"),
    HairSpec(36, "short_cap", width_scale=0.95, notes="Short brushed-up crew cut"),
    HairSpec(37, "single_bun", tail_width=4, notes="Top bun with tidy sides"),
    HairSpec(
        38,
        "pompadour_flattop",
        width_scale=0.90,
        notes="Slicked-back tall rockabilly pompadour",
    ),
    HairSpec(39, "ponytail", tail_width=5, notes="High puffy voluminous back ponytail"),
    HairSpec(
        40,
        "classic_layered",
        width_scale=0.95,
        notes="Sleek side-parted emo layered cut",
    ),
    HairSpec(41, "classic_layered", notes="Tousled layered cut with forward sweep"),
    HairSpec(
        42, "classic_layered", width_scale=0.95, notes="Neat short-medium parted bob"
    ),
    HairSpec(43, "classic_layered", notes="Rounded bowl bob cut"),
    HairSpec(
        44, "pompadour_flattop", width_scale=0.85, notes="Tall pointed beehive bouffant"
    ),
    HairSpec(45, "classic_layered", notes="Medium layered chin-length cut"),
    HairSpec(46, "classic_layered", notes="Sleek straight shoulder-length bob"),
    HairSpec(47, "ponytail", tail_width=5, notes="Large voluminous wavy back ponytail"),
    HairSpec(48, "ponytail", tail_width=4, notes="Tall high-looping anime ponytail"),
    HairSpec(49, "single_bun", tail_width=4, notes="Classic round back bun"),
    HairSpec(50, "short_cap", width_scale=0.92, notes="Tight close-cropped short hair"),
    HairSpec(51, "ponytail", tail_width=4, notes="Sweeping S-curve wavy back ponytail"),
    HairSpec(52, "classic_layered", notes="Straight parted medium-length bob"),
    HairSpec(
        53, "mohawk_crest", width_scale=0.45, notes="Tall swept-forward mohawk crest"
    ),
    HairSpec(
        54, "spiky_radial", width_scale=1.10, notes="Shaggy radial-spiky fringe cut"
    ),
    HairSpec(
        55, "classic_layered", width_scale=1.05, notes="Choppy tousled medium hair"
    ),
    HairSpec(
        56, "long_flowing", width_scale=1.15, notes="Wild wavy extra-long flowing mane"
    ),
    HairSpec(
        57,
        "long_flowing",
        facial_hair="full_beard",
        width_scale=1.05,
        notes="Long straight hair with full beard",
    ),
    HairSpec(
        58,
        "long_flowing",
        facial_hair="full_beard",
        width_scale=1.05,
        notes="Long flowing hair with rounded full beard",
    ),
    HairSpec(
        59,
        "classic_layered",
        facial_hair="long_beard",
        notes="Short-medium hair with long pointed beard",
    ),
    HairSpec(
        60,
        "classic_layered",
        facial_hair="long_beard",
        notes="Short-medium hair with long thick beard",
    ),
    # --- 61..90 ---
    HairSpec(
        61,
        "short_cap",
        facial_hair="full_beard",
        notes="Short neat hair with full beard",
    ),
    HairSpec(
        62,
        "short_cap",
        facial_hair="short_beard",
        notes="Short neat hair with close-cropped beard",
    ),
    HairSpec(
        63,
        "classic_layered",
        facial_hair="full_beard",
        notes="Medium tousled hair with full pointed beard",
    ),
    HairSpec(
        64,
        "classic_layered",
        facial_hair="long_beard",
        notes="Swept shoulder-back hair with long pointed beard",
    ),
    HairSpec(
        65, "long_flowing", width_scale=1.05, notes="Straight very long flowing hair"
    ),
    HairSpec(
        66,
        "long_flowing",
        width_scale=1.05,
        notes="Straight very long side-swept flowing hair",
    ),
    HairSpec(
        67,
        "long_flowing",
        width_scale=1.05,
        notes="Long straight flowing hair with bangs",
    ),
    HairSpec(68, "braid_dreads", tail_width=4, notes="Long woven low back braid"),
    HairSpec(
        69, "long_flowing", width_scale=1.05, notes="Thick long wavy flowing hair"
    ),
    HairSpec(
        70, "long_flowing", width_scale=1.05, notes="Medium-long layered flowing hair"
    ),
    HairSpec(
        71, "long_flowing", width_scale=1.00, notes="Sleek parted long flowing hair"
    ),
    HairSpec(
        72, "long_flowing", width_scale=1.05, notes="Long straight hair with full bangs"
    ),
    HairSpec(
        73,
        "long_flowing",
        width_scale=1.05,
        notes="Long flowing hair with angled bangs",
    ),
    HairSpec(
        74, "braid_dreads", tail_width=4, notes="Thick extra-long braided back hair"
    ),
    HairSpec(
        75,
        "classic_layered",
        facial_hair="mustache",
        notes="Swept hair with long handlebar mustache",
    ),
    HairSpec(
        76, "short_cap", facial_hair="goatee", notes="Short hair with neat chin goatee"
    ),
    HairSpec(
        77,
        "balding_ring",
        facial_hair="goatee",
        width_scale=0.90,
        notes="Bald scalp with narrow chin goatee",
    ),
    HairSpec(
        78,
        "classic_layered",
        facial_hair="mustache",
        notes="Tousled short hair with pointed handlebar mustache",
    ),
    HairSpec(
        79, "single_bun", tail_width=4, notes="Neat medium hair with low-back bun"
    ),
    HairSpec(
        80, "single_bun", tail_width=4, notes="Medium hair with bangs and back bun"
    ),
    HairSpec(81, "ponytail", tail_width=4, notes="Long straight high back ponytail"),
    HairSpec(
        82, "ponytail", tail_width=4, notes="Very high arcing extra-long ponytail"
    ),
    HairSpec(83, "short_cap", width_scale=0.95, notes="Short tidy parted crop"),
    HairSpec(
        84,
        "twin_buns_pigtails",
        tail_width=5,
        twin_offset_x=5,
        notes="Large fluffy high twin puffs",
    ),
    HairSpec(
        85, "classic_layered", width_scale=1.10, notes="Puffy rounded bouffant bob"
    ),
    HairSpec(86, "braid_dreads", tail_width=4, notes="Long thick woven back braid"),
    HairSpec(
        87, "ponytail", tail_width=5, notes="High voluminous wavy extra-long ponytail"
    ),
    HairSpec(
        88, "long_flowing", width_scale=1.10, notes="Extra-long curly cascading hair"
    ),
    HairSpec(
        89,
        "classic_layered",
        facial_hair="goatee",
        notes="Medium hair with pointed chin goatee",
    ),
    HairSpec(
        90,
        "braid_dreads",
        tail_width=3,
        side_braid="right",
        notes="Medium hair with long front-shoulder side braid",
    ),
    # --- 91..120 ---
    HairSpec(
        91, "single_bun", tail_width=5, notes="Full rounded high-back chignon bun"
    ),
    HairSpec(92, "ponytail", tail_width=4, notes="Medium wavy low-back ponytail"),
    HairSpec(
        93, "spiky_radial", width_scale=1.15, notes="Wild swept-back long anime spikes"
    ),
    HairSpec(94, "short_cap", width_scale=0.95, notes="Short tidy side-parted crop"),
    HairSpec(
        95,
        "ponytail",
        facial_hair="short_beard",
        tail_width=3,
        notes="Shaved-front warrior topknot ponytail with chinstrap beard",
    ),
    HairSpec(96, "classic_layered", notes="Straight pageboy chin bob"),
    HairSpec(
        97,
        "balding_ring",
        width_scale=1.00,
        notes="Classic horseshoe balding ring with bare crown",
    ),
    HairSpec(98, "single_bun", tail_width=5, notes="Prominent high spherical top bun"),
    HairSpec(99, "afro_curly", width_scale=1.15, notes="Messy curly ringlet halo"),
    HairSpec(100, "afro_curly", width_scale=1.15, notes="Medium curly afro puff"),
    HairSpec(
        101,
        "afro_curly",
        facial_hair="full_beard",
        width_scale=1.15,
        notes="Wild curly bushy hair with scraggly full beard",
    ),
    HairSpec(
        102,
        "long_flowing",
        width_scale=1.10,
        notes="Wavy shoulder-to-mid-back flowing curls",
    ),
    HairSpec(
        103, "long_flowing", width_scale=1.10, notes="Curly medium-long wavy drape"
    ),
    HairSpec(
        104, "long_flowing", width_scale=1.10, notes="Full wavy mid-back flowing hair"
    ),
    HairSpec(
        105,
        "long_flowing",
        width_scale=1.00,
        notes="Sleek medium-long hair with wispy cheek strands",
    ),
    HairSpec(106, "classic_layered", notes="Neat voluminous short-medium wave"),
    HairSpec(
        107,
        "long_flowing",
        width_scale=1.05,
        notes="Very long flowing hair with signature ahoge cowlick",
    ),
    HairSpec(
        108,
        "classic_layered",
        width_scale=1.05,
        notes="Thick rounded chin-length bob framing cheeks",
    ),
    HairSpec(
        109,
        "balding_ring",
        width_scale=0.50,
        notes="Shaved scalp with tiny center top loop tuft",
    ),
    HairSpec(
        110, "ponytail", tail_width=3, notes="Low jutting horizontal ninja ponytail"
    ),
    HairSpec(
        111,
        "classic_layered",
        width_scale=1.05,
        notes="Flared medium bob with tall curved ahoge",
    ),
    HairSpec(
        112,
        "short_cap",
        width_scale=0.95,
        notes="Short cut with messy forward-swept bangs",
    ),
    HairSpec(
        113,
        "braid_dreads",
        tail_width=3,
        side_braid="right",
        notes="Pulled-back hair with single long front-shoulder braid",
    ),
    HairSpec(
        114,
        "mohawk_crest",
        width_scale=0.45,
        notes="Short tapered upright undercut mohawk",
    ),
    HairSpec(115, "short_cap", width_scale=0.95, notes="Short flat-parted crop"),
    HairSpec(
        116, "short_cap", width_scale=0.92, notes="Very short close-cropped buzz cut"
    ),
    HairSpec(
        117,
        "short_cap",
        facial_hair="short_beard",
        notes="Short neat hair with tight chinstrap beard",
    ),
    HairSpec(
        118,
        "short_cap",
        facial_hair="goatee",
        notes="Short hair with small chin goatee",
    ),
    HairSpec(
        119,
        "short_cap",
        facial_hair="mustache",
        notes="Short hair with neat handlebar mustache",
    ),
    HairSpec(
        120,
        "classic_layered",
        facial_hair="mustache",
        notes="Medium hair with thick curled handlebar mustache",
    ),
    # --- 121..150 ---
    HairSpec(
        121,
        "short_cap",
        facial_hair="goatee",
        notes="Short swept hair with pointed chin goatee",
    ),
    HairSpec(
        122,
        "short_cap",
        facial_hair="short_beard",
        notes="Short buzz with thin jaw stubble",
    ),
    HairSpec(
        123, "short_cap", width_scale=0.92, notes="Tight short hair with neat sideburns"
    ),
    HairSpec(124, "ponytail", tail_width=5, notes="Tall stacked topknot high ponytail"),
    HairSpec(
        125, "afro_curly", width_scale=1.15, notes="Compact rounded curly mini-afro"
    ),
    HairSpec(126, "ponytail", tail_width=3, notes="Looped samurai topknot ponytail"),
    HairSpec(127, "afro_curly", width_scale=1.25, notes="Wide flared curly puff"),
    HairSpec(128, "spiky_radial", width_scale=1.25, notes="Massive wild radial spikes"),
    HairSpec(
        129, "afro_curly", width_scale=1.30, notes="Huge bumpy textured afro cloud"
    ),
    HairSpec(
        130, "afro_curly", width_scale=1.20, notes="High angular swept-back curly afro"
    ),
    HairSpec(131, "short_cap", width_scale=0.95, notes="Short tidy parted crop"),
    HairSpec(
        132,
        "spiky_radial",
        width_scale=1.15,
        notes="Flame-like upward swept anime spikes",
    ),
    HairSpec(133, "ponytail", tail_width=4, notes="Long sweeping low-back ponytail"),
    HairSpec(
        134,
        "long_flowing",
        width_scale=1.15,
        notes="Wild windswept long anime hair with high cowlick",
    ),
    HairSpec(135, "ponytail", tail_width=4, notes="Extra-long wavy back ponytail"),
    HairSpec(136, "short_cap", width_scale=0.95, notes="Short slightly tousled crop"),
    HairSpec(
        137,
        "mohawk_crest",
        facial_hair="full_beard",
        width_scale=0.50,
        notes="Shaved-sides undercut mohawk with full beard",
    ),
    HairSpec(
        138, "short_cap", width_scale=0.98, notes="Short straight curtain bowl cut"
    ),
    HairSpec(
        139,
        "mohawk_crest",
        width_scale=0.45,
        notes="Clean shaved-sides flat-top undercut mohawk",
    ),
    HairSpec(
        140,
        "balding_ring",
        facial_hair="short_beard",
        width_scale=1.00,
        notes="Bald crown with side ring and short beard",
    ),
    HairSpec(
        141, "classic_layered", width_scale=0.95, notes="Slicked-back medium hair"
    ),
    HairSpec(142, "short_cap", width_scale=0.95, notes="Short combed-back crop"),
    HairSpec(143, "classic_layered", notes="Fluffy messy short-medium curls"),
    HairSpec(
        144, "single_bun", tail_width=4, notes="Neat hair with centered high top bun"
    ),
    HairSpec(145, "short_cap", width_scale=0.90, notes="Ultra-short buzz cut"),
    HairSpec(
        146,
        "twin_buns_pigtails",
        tail_width=4,
        twin_offset_x=5,
        notes="Perky twin side pigtails",
    ),
    HairSpec(
        147,
        "long_flowing",
        width_scale=1.15,
        notes="Extra-long voluminous flowing hair with crown tuft",
    ),
    HairSpec(
        148,
        "short_cap",
        facial_hair="short_beard",
        notes="Close buzz with tidy short beard",
    ),
    HairSpec(
        149,
        "classic_layered",
        facial_hair="short_beard",
        notes="Short tousled hair with short beard",
    ),
    HairSpec(
        150,
        "classic_layered",
        facial_hair="goatee",
        notes="Messy short hair with small chin goatee",
    ),
    # --- 151..180 ---
    HairSpec(
        151,
        "classic_layered",
        facial_hair="goatee",
        notes="Short combed hair with neat chin goatee",
    ),
    HairSpec(
        152,
        "classic_layered",
        facial_hair="goatee",
        notes="Medium swept hair with pointed chin goatee",
    ),
    HairSpec(
        153,
        "balding_ring",
        facial_hair="full_beard",
        width_scale=0.95,
        notes="Bald crown with wisps and thick full beard",
    ),
    HairSpec(
        154,
        "mohawk_crest",
        facial_hair="full_beard",
        width_scale=0.50,
        notes="Swept undercut mohawk with full beard",
    ),
    HairSpec(
        155,
        "classic_layered",
        facial_hair="long_beard",
        notes="Swept-up wild hair with thick long beard",
    ),
    HairSpec(
        156,
        "classic_layered",
        facial_hair="full_beard",
        notes="Brushed-up short hair with full squared beard",
    ),
    HairSpec(
        157,
        "mohawk_crest",
        facial_hair="short_beard",
        width_scale=0.45,
        notes="Narrow pointed mohawk with chinstrap beard",
    ),
    HairSpec(
        158,
        "classic_layered",
        facial_hair="long_beard",
        notes="Messy medium hair with long full beard",
    ),
    HairSpec(
        159,
        "classic_layered",
        facial_hair="long_beard",
        notes="Windswept hair with extra-long pointed beard",
    ),
    HairSpec(
        160,
        "classic_layered",
        facial_hair="full_beard",
        notes="Shaggy swept-back hair with full beard",
    ),
    HairSpec(
        161,
        "balding_ring",
        width_scale=1.00,
        notes="Balding crown with fluffy side and back fringe",
    ),
    HairSpec(
        162,
        "short_cap",
        facial_hair="short_beard",
        notes="Short neat hair with short beard",
    ),
    HairSpec(
        163, "ponytail", tail_width=4, notes="Long curved back ponytail with bangs"
    ),
    HairSpec(
        164,
        "spiky_radial",
        width_scale=1.20,
        notes="Dramatic curved sweeping anime spikes",
    ),
    HairSpec(
        165,
        "spiky_radial",
        width_scale=1.15,
        notes="Swirling anime spikes with curled rear tail (42px source PNG)",
    ),
    HairSpec(
        166,
        "long_flowing",
        facial_hair="short_beard",
        width_scale=1.05,
        notes="Shaggy shoulder-length hair with short beard",
    ),
    HairSpec(
        167,
        "long_flowing",
        width_scale=1.00,
        notes="Smooth shoulder-length medium-long hair",
    ),
    HairSpec(
        168,
        "twin_buns_pigtails",
        tail_width=5,
        twin_offset_x=5,
        notes="Big fluffy high twin buns",
    ),
    HairSpec(169, "single_bun", tail_width=5, notes="Large smooth high back bun"),
    HairSpec(
        170, "mohawk_crest", width_scale=0.50, notes="Spiky upright undercut mohawk"
    ),
    HairSpec(
        171,
        "afro_curly",
        eye_cover=True,
        width_scale=1.20,
        notes="Bushy shaggy bangs completely covering eyes",
    ),
    HairSpec(172, "ponytail", tail_width=4, notes="Perky horizontal back ponytail"),
    HairSpec(
        173,
        "pompadour_flattop",
        width_scale=0.88,
        notes="Tall cylindrical flat-top tower",
    ),
    HairSpec(
        174,
        "long_flowing",
        width_scale=1.05,
        notes="Thick straight extra-long hair with front locks",
    ),
    HairSpec(
        175,
        "long_flowing",
        width_scale=1.10,
        notes="Wavy long hair with curling front-shoulder locks",
    ),
    HairSpec(
        176,
        "long_flowing",
        width_scale=1.05,
        notes="Long flowing hair with thin front cheek strands",
    ),
    HairSpec(
        177,
        "long_flowing",
        eye_cover=True,
        width_scale=1.05,
        notes="Very long straight hair with eye-covering bangs",
    ),
    HairSpec(
        178,
        "long_flowing",
        eye_cover=True,
        width_scale=1.15,
        notes="Heavy shaggy long hair covering face and eyes",
    ),
    HairSpec(
        179,
        "classic_layered",
        eye_cover=True,
        width_scale=1.10,
        notes="Shaggy mushroom bob covering eyes",
    ),
    HairSpec(
        180,
        "long_flowing",
        width_scale=1.05,
        notes="Sleek extra-long straight back hair",
    ),
    # --- 181..210 ---
    HairSpec(
        181,
        "ponytail",
        tail_width=4,
        notes="Very long ponytail with tufted front bangs",
    ),
    HairSpec(
        182,
        "single_bun",
        tail_width=5,
        notes="Half-up high top bun with long flowing back drape",
    ),
    HairSpec(
        183, "braid_dreads", tail_width=4, notes="Long textured wavy back dreadlocks"
    ),
    HairSpec(
        184,
        "braid_dreads",
        tail_width=3,
        side_braid="both",
        notes="Twin front-shoulder braided locks",
    ),
    HairSpec(
        185,
        "long_flowing",
        width_scale=1.05,
        notes="Medium-long layered hair with front shoulder locks",
    ),
    HairSpec(
        186, "long_flowing", width_scale=1.00, notes="Medium-long straight parted hair"
    ),
    HairSpec(187, "short_cap", width_scale=0.92, notes="Clean-cut short slicked crop"),
    HairSpec(188, "short_cap", width_scale=0.95, notes="Short neatly parted hair"),
    HairSpec(189, "classic_layered", width_scale=1.05, notes="Rounded pageboy bob"),
    HairSpec(
        190,
        "pompadour_flattop",
        width_scale=0.85,
        notes="Extreme forward-jutting pompadour",
    ),
    HairSpec(191, "short_cap", width_scale=0.98, notes="Classic neat bowl cut"),
    HairSpec(192, "braid_dreads", tail_width=4, notes="Long braided back cascade"),
    HairSpec(
        193,
        "long_flowing",
        width_scale=1.15,
        notes="Voluminous wavy mid-back hair with front locks",
    ),
    HairSpec(
        194,
        "braid_dreads",
        tail_width=4,
        notes="Long braided tail with tufted ear-like crown",
    ),
    HairSpec(
        195, "long_flowing", width_scale=1.05, notes="Extra-long curved flowing hair"
    ),
    HairSpec(196, "ponytail", tail_width=4, notes="High puffy medium ponytail"),
    HairSpec(
        197,
        "long_flowing",
        width_scale=1.15,
        notes="Extra-long lush flowing hair with long front locks",
    ),
    HairSpec(
        198, "classic_layered", width_scale=1.08, notes="Thick chin-length rounded bob"
    ),
    HairSpec(199, "classic_layered", notes="Short-medium rounded bob"),
    HairSpec(200, "ponytail", tail_width=3, notes="Low perky back ponytail"),
    HairSpec(
        201,
        "balding_ring",
        width_scale=1.00,
        notes="Bald crown with shoulder-length back skullet",
    ),
    HairSpec(
        202,
        "balding_ring",
        facial_hair="short_beard",
        width_scale=1.00,
        notes="Bald crown skullet with chin beard",
    ),
    HairSpec(
        203,
        "classic_layered",
        facial_hair="full_beard",
        notes="Medium swept hair with full beard",
    ),
    HairSpec(
        204,
        "short_cap",
        facial_hair="mustache",
        notes="Short hair with curled handlebar mustache",
    ),
    HairSpec(
        205,
        "classic_layered",
        facial_hair="mustache",
        notes="Shaggy medium hair with bushy curled mustache",
    ),
    HairSpec(
        206,
        "pompadour_flattop",
        facial_hair="long_beard",
        width_scale=0.90,
        notes="Large forward pompadour with long pointed beard",
    ),
    HairSpec(
        207,
        "long_flowing",
        facial_hair="long_beard",
        width_scale=1.10,
        notes="Long flowing hair with huge wizard beard",
    ),
    HairSpec(
        208,
        "short_cap",
        facial_hair="short_beard",
        notes="Short neat hair with mustache and chinstrap beard",
    ),
    HairSpec(
        209,
        "long_flowing",
        facial_hair="long_beard",
        width_scale=1.15,
        notes="Wild long hair with massive dwarf chest beard",
    ),
    HairSpec(210, "spiky_radial", width_scale=1.15, notes="High anime spiky tufts"),
    # --- 211..228 ---
    HairSpec(211, "spiky_radial", width_scale=1.10, notes="Swept-up spiky anime hair"),
    HairSpec(
        212,
        "spiky_radial",
        width_scale=1.20,
        notes="Wide bushy multi-directional anime spikes",
    ),
    HairSpec(
        213,
        "spiky_radial",
        width_scale=1.05,
        notes="Swept-back tall flame-crest spikes",
    ),
    HairSpec(
        214, "spiky_radial", width_scale=1.15, notes="Tall multi-spiked anime crown"
    ),
    HairSpec(
        215,
        "spiky_radial",
        width_scale=1.25,
        notes="Extra-long spiky Super-Saiyan-style mane",
    ),
    HairSpec(
        216, "spiky_radial", width_scale=1.10, notes="Wide upward spiky flat-top crown"
    ),
    HairSpec(
        217,
        "classic_layered",
        facial_hair="mask_beard",
        width_scale=1.05,
        notes="Full head-and-jaw wrap framing face",
    ),
    HairSpec(
        218,
        "classic_layered",
        facial_hair="mask_beard",
        width_scale=1.05,
        notes="Sleek head-and-jaw wrap framing face",
    ),
    HairSpec(
        219,
        "classic_layered",
        facial_hair="mask_beard",
        width_scale=1.05,
        notes="Full face-covering wrap-beard leaving eye slit open",
    ),
    HairSpec(
        220,
        "classic_layered",
        facial_hair="mask_beard",
        width_scale=1.05,
        notes="Full face-covering wrap-beard with narrow eye slit",
    ),
    HairSpec(
        221, "short_cap", width_scale=0.92, notes="Very short swept-back tight crop"
    ),
    HairSpec(222, "classic_layered", notes="Short-medium tousled choppy hair"),
    HairSpec(
        223, "mohawk_crest", width_scale=0.45, notes="Short tidy upright mohawk crest"
    ),
    HairSpec(224, "short_cap", width_scale=0.95, notes="Short neat bangs crop"),
    HairSpec(225, "short_cap", width_scale=0.92, notes="Short side-swept tight crop"),
    HairSpec(
        226, "short_cap", width_scale=0.90, notes="Ultra-short close-cropped buzz cut"
    ),
    HairSpec(
        227,
        "mohawk_crest",
        width_scale=0.48,
        notes="Rounded puffy undercut mohawk crest",
    ),
    HairSpec(
        228,
        "long_flowing",
        width_scale=1.15,
        notes="Voluminous layered long hair with sweeping bangs and ahoge",
    ),
)

HAIR_SPECS: dict[int, HairSpec] = {spec.hair_id: spec for spec in _RAW_SPECS}


def validate_specs() -> None:
    """Validate completeness, enum membership, special IDs, and parameter bounds."""
    if len(_RAW_SPECS) != 228:
        raise ValueError(f"Expected 228 raw specs, found {len(_RAW_SPECS)}")

    expected_ids = set(range(1, 229))
    actual_ids = set(HAIR_SPECS.keys())
    if actual_ids != expected_ids:
        missing = sorted(expected_ids - actual_ids)
        extra = sorted(actual_ids - expected_ids)
        raise ValueError(f"HAIR_SPECS key mismatch: missing={missing}, extra={extra}")

    valid_archetypes = set(ARCHETYPES)
    valid_facial_hairs = set(FACIAL_HAIRS)
    valid_side_braids = set(SIDE_BRAIDS)

    for hair_id, spec in HAIR_SPECS.items():
        if spec.hair_id != hair_id:
            raise ValueError(
                f"Key {hair_id} does not match spec.hair_id={spec.hair_id}"
            )
        if spec.archetype not in valid_archetypes:
            raise ValueError(f"Hair #{hair_id}: invalid archetype {spec.archetype!r}")
        if spec.facial_hair not in valid_facial_hairs:
            raise ValueError(
                f"Hair #{hair_id}: invalid facial_hair {spec.facial_hair!r}"
            )
        if spec.side_braid not in valid_side_braids:
            raise ValueError(f"Hair #{hair_id}: invalid side_braid {spec.side_braid!r}")
        if not isinstance(spec.eye_cover, bool):
            raise TypeError(f"Hair #{hair_id}: eye_cover must be bool")
        if spec.eye_cover and hair_id not in EYE_COVER_IDS:
            raise ValueError(f"Hair #{hair_id}: unexpected eye_cover=True")
        if not spec.eye_cover and hair_id in EYE_COVER_IDS:
            raise ValueError(f"Hair #{hair_id}: expected eye_cover=True")
        if not (0.35 <= spec.width_scale <= 1.50):
            raise ValueError(
                f"Hair #{hair_id}: width_scale={spec.width_scale} out of [0.35, 1.50]"
            )
        if not (2 <= spec.tail_width <= 8):
            raise ValueError(
                f"Hair #{hair_id}: tail_width={spec.tail_width} out of [2, 8]"
            )
        if not (3 <= spec.twin_offset_x <= 8):
            raise ValueError(
                f"Hair #{hair_id}: twin_offset_x={spec.twin_offset_x} out of [3, 8]"
            )
        if not spec.notes.strip():
            raise ValueError(f"Hair #{hair_id}: notes must be non-empty")

    if HAIR_SPECS[1].archetype != "handcrafted_default":
        raise ValueError("Hair #1 must have archetype='handcrafted_default'")
    if HAIR_SPECS[16].archetype != "bald":
        raise ValueError("Hair #16 must have archetype='bald'")

    for hair_id, spec in HAIR_SPECS.items():
        if hair_id != 1 and spec.archetype == "handcrafted_default":
            raise ValueError(
                f"Only hair #1 may use handcrafted_default (found #{hair_id})"
            )
        if hair_id != 16 and spec.archetype == "bald":
            raise ValueError(f"Only hair #16 may use bald (found #{hair_id})")


def summarize_specs() -> tuple[Counter[str], Counter[str]]:
    """Return (archetype_counts, facial_hair_counts)."""
    arch_counts = Counter(s.archetype for s in HAIR_SPECS.values())
    facial_counts = Counter(s.facial_hair for s in HAIR_SPECS.values())
    return arch_counts, facial_counts


if __name__ == "__main__":
    validate_specs()
    arch_counts, facial_counts = summarize_specs()
    print(f"Validated {len(HAIR_SPECS)} hair specs.")
    print("Archetypes:")
    for name in ARCHETYPES:
        print(f"  {name:22s}: {arch_counts[name]}")
    print("Facial hairs:")
    for name in FACIAL_HAIRS:
        print(f"  {name:22s}: {facial_counts[name]}")
