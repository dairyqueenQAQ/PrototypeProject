"""Low-poly props for the mountain prototype (run inside Blender 4.5).

    exec(open(r"<repo>/ArtSource/Models/build_props.py", encoding="utf-8").read(), {"__name__": "__main__"})

Every model is authored in *Unity* coordinates (X right, Y up, Z forward, metres) and converted
at the end, so numbers here match the greybox numbers in MountainBuilder.cs one to one.
The FBX export below maps Blender (x, y, z) -> Unity (-x, z, -y); `finish()` applies the inverse.
Materials are named after the Unity palette (M_Bird, M_Leaf, ...) so Unity can remap them
onto Assets/_Prototype/Materials/M_*.mat.
"""
import bpy, bmesh, math, os, random
from mathutils import Matrix, Vector

ROOT = r"C:\Users\zdq\unity\PrototypeProject"
BLEND = os.path.join(ROOT, "ArtSource", "Models", "props.blend")
FBX_DIR = os.path.join(ROOT, "Assets", "_Prototype", "Art", "Models")

PALETTE = {
    "Bird": "#F4C431", "BirdLight": "#F8D96A", "BirdWing": "#E2A52B", "Beak": "#E8833A", "Eye": "#2C2A28",
    "Fish": "#F27A32", "FishFin": "#F7A35C", "FishBelly": "#FBD2A6", "Net": "#F7F7F7",
    "Leaf": "#4E9A4F", "LeafLight": "#7DBB5C", "Vine": "#3F9447", "VineStem": "#6B7F3A",
    "Trunk": "#8A5D3B", "Wood": "#B07A45", "WoodLight": "#C99A62", "WoodDark": "#7E5634",
    "Stone": "#D5D0C6", "Rubble": "#97918A", "Rock": "#A99C8C",
}

# Unity (x, y, z) -> Blender (-x, -z, y)
MAP = Matrix(((-1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))


def srgb(h):
    h = h.lstrip("#")
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return (*out, 1.0)


def get_mat(key):
    name = "M_" + key
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    col = srgb(PALETTE[key])
    bsdf.inputs["Base Color"].default_value = col
    bsdf.inputs["Roughness"].default_value = 0.9
    bsdf.inputs["Metallic"].default_value = 0.0
    m.diffuse_color = col
    return m


def E(rot):
    """Unity Euler (degrees) -> matrix, Unity order (Z, then X, then Y)."""
    rx, ry, rz = (math.radians(a) for a in rot)
    return Matrix.Rotation(ry, 4, "Y") @ Matrix.Rotation(rx, 4, "X") @ Matrix.Rotation(rz, 4, "Z")


def V(p):
    return Vector(p)


class Model:
    def __init__(self, name, seed=1):
        self.name = name
        self.bm = bmesh.new()
        self.mats = []
        self.rng = random.Random(seed)
        self.scale = 1.0  # uniform scale about the pivot, applied in finish()

    # ---- bookkeeping
    def mi(self, key):
        if key not in self.mats:
            self.mats.append(key)
        return self.mats.index(key)

    def tag(self, faces, key):
        idx = self.mi(key)
        for f in faces:
            f.material_index = idx
        return list(faces)

    def faces_of(self, verts):
        return {f for v in verts for f in v.link_faces}

    def r(self, a, b):
        return self.rng.uniform(a, b)

    def jitter(self, verts, j):
        if j <= 0:
            return
        for v in verts:
            v.co += Vector((self.r(-j, j), self.r(-j, j), self.r(-j, j)))

    # ---- primitives (all closed, so normals can be recalculated at the end)
    def box(self, c, size, key, rot=(0, 0, 0)):
        m = Matrix.Translation(V(c)) @ E(rot) @ Matrix.Diagonal((*size, 1))
        res = bmesh.ops.create_cube(self.bm, size=1.0, matrix=m)
        return self.tag(self.faces_of(res["verts"]), key)

    def blob(self, c, rad, key, sub=1, jit=0.0, rot=(0, 0, 0)):
        m = Matrix.Translation(V(c)) @ E(rot) @ Matrix.Diagonal((*rad, 1))
        res = bmesh.ops.create_icosphere(self.bm, subdivisions=sub, radius=1.0, matrix=m)
        self.jitter(res["verts"], jit)
        return self.tag(self.faces_of(res["verts"]), key)

    def _bridge(self, rings, n):
        bm = self.bm
        faces = []
        for a, b in zip(rings, rings[1:]):
            if len(a) == 1 and len(b) == 1:
                continue
            if len(a) == 1:
                faces += [bm.faces.new((a[0], b[k], b[(k + 1) % n])) for k in range(n)]
            elif len(b) == 1:
                faces += [bm.faces.new((a[k], a[(k + 1) % n], b[0])) for k in range(n)]
            else:
                faces += [bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k])) for k in range(n)]
        if len(rings[0]) > 1:
            faces.append(bm.faces.new(rings[0]))
        if len(rings[-1]) > 1:
            faces.append(bm.faces.new(rings[-1]))
        return faces

    def tube(self, pts, radii, key, n=6, phase=0.0):
        """Polyline tube; a radius of 0 at an end makes a point (cone tip)."""
        pts = [V(p) for p in pts]
        N = len(pts)
        if isinstance(radii, (int, float)):
            radii = [radii] * N
        rings, prev = [], None
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, N - 1)] - pts[max(i - 1, 0)]).normalized()
            if prev is None:
                ref = Vector((0, 1, 0)) if abs(t.y) < 0.9 else Vector((1, 0, 0))
            else:
                ref = prev
            nrm = (ref - t * ref.dot(t)).normalized()
            b = t.cross(nrm)
            prev = nrm
            rr = radii[i]
            if rr <= 1e-6:
                rings.append([self.bm.verts.new(p)])
            else:
                rings.append([self.bm.verts.new(p + (math.cos(phase + 2 * math.pi * k / n) * nrm +
                                                     math.sin(phase + 2 * math.pi * k / n) * b) * rr)
                              for k in range(n)])
        return self.tag(self._bridge(rings, n), key)

    def lathe(self, c, prof, key, n=8):
        """Rings around the local Z axis: prof = [(z, rx, ry), ...]; r == 0 makes a tip. Vertex 0 is on top."""
        c = V(c)
        rings = []
        for z, rx, ry in prof:
            if rx <= 1e-6:
                rings.append([self.bm.verts.new(c + Vector((0, 0, z)))])
            else:
                rings.append([self.bm.verts.new(c + Vector((rx * math.sin(2 * math.pi * k / n),
                                                            ry * math.cos(2 * math.pi * k / n), z)))
                              for k in range(n)])
        return self.tag(self._bridge(rings, n), key)

    def loft(self, profile, stations, key):
        """Sweep a 2D (x, y) profile along Z. stations = [(z, scale, dx, dy), ...] (scale about profile origin)."""
        rings = []
        n = len(profile)
        for z, s, dx, dy in stations:
            rings.append([self.bm.verts.new(Vector((x * s + dx, y * s + dy, z))) for x, y in profile])
        return self.tag(self._bridge(rings, n), key)

    def slab(self, pts, thick, key, normal=None):
        """Planar polygon extruded symmetrically along its normal."""
        pts = [V(p) for p in pts]
        if normal is None:
            normal = (pts[1] - pts[0]).cross(pts[2] - pts[0])
        d = V(normal).normalized() * (thick / 2)
        A = [self.bm.verts.new(p + d) for p in pts]
        B = [self.bm.verts.new(p - d) for p in pts]
        n = len(pts)
        faces = [self.bm.faces.new(A), self.bm.faces.new(B[::-1])]
        faces += [self.bm.faces.new((A[k], A[(k + 1) % n], B[(k + 1) % n], B[k])) for k in range(n)]
        return self.tag(faces, key)

    def hull(self, pts, key):
        vs = [self.bm.verts.new(V(p)) for p in pts]
        res = bmesh.ops.convex_hull(self.bm, input=vs, use_existing_faces=False)
        faces = [g for g in res["geom"] if isinstance(g, bmesh.types.BMFace)]
        loose = list(dict.fromkeys(g for g in res["geom_interior"] + res["geom_unused"]
                                   if isinstance(g, bmesh.types.BMVert) and g.is_valid and not g.link_faces))
        if loose:
            bmesh.ops.delete(self.bm, geom=loose, context="VERTS")
        return self.tag(faces, key)

    def leaf(self, base, d, key, L=0.3, W=0.18, T=0.025, nrm=None):
        """Thick diamond leaf from base along d; nrm is the face direction (default: up-ish)."""
        base, d = V(base), V(d).normalized()
        n = V(nrm) if nrm else Vector((0, 1, 0))
        n = n - d * n.dot(d)
        if n.length < 1e-4:
            n = Vector((1, 0, 0)) - d * d.x
        n.normalize()
        side = d.cross(n).normalized()
        mid = base + d * (L * 0.42)
        bm = self.bm
        b, t = bm.verts.new(base), bm.verts.new(base + d * L)
        l, r = bm.verts.new(mid + side * W / 2), bm.verts.new(mid - side * W / 2)
        up, dn = bm.verts.new(mid + n * T), bm.verts.new(mid - n * T)
        faces = [bm.faces.new(q) for q in ((b, l, up), (l, t, up), (t, r, up), (r, b, up),
                                           (b, dn, l), (l, dn, t), (t, dn, r), (r, dn, b))]
        return self.tag(faces, key)

    def rock(self, c, size, key, chamfer=0.25, jit=0.06, flat_top=True, seg=8):
        """Faceted boulder: convex hull of jittered rings. size = (sx, sy, sz) full extents, c = bottom centre."""
        c = V(c)
        sx, sy, sz = size
        rings = [(0.0, 0.85), (0.35, 1.0), (0.75, 1.0 - chamfer * 0.4), (1.0, 1.0 - chamfer)]
        pts = []
        for h, s in rings:
            off = self.r(0, math.pi)
            for k in range(seg):
                a = off + 2 * math.pi * k / seg
                y = h * sy if (flat_top and h == 1.0) else h * sy + self.r(-jit, jit) * sy
                pts.append(c + Vector((math.cos(a) * sx / 2 * s * self.r(0.86, 1.0), y,
                                       math.sin(a) * sz / 2 * s * self.r(0.86, 1.0))))
        return self.hull(pts, key)

    def recolor(self, faces, key, test):
        """Re-material the faces of one closed piece that pass test(face); normals are made outward first."""
        faces = [f for f in faces if f.is_valid]
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        idx = self.mi(key)
        for f in faces:
            f.normal_update()
            if test(f):
                f.material_index = idx

    # ---- output
    def finish(self, layout=(0, 0, 0)):
        bm = self.bm
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6)
        if self.scale != 1.0:
            bmesh.ops.scale(bm, vec=(self.scale,) * 3, verts=bm.verts[:])
        bmesh.ops.transform(bm, matrix=MAP, verts=bm.verts[:])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        me = bpy.data.meshes.get(self.name) or bpy.data.meshes.new(self.name)
        me.materials.clear()  # before to_mesh, or material indices are wiped
        for k in self.mats:
            me.materials.append(get_mat(k))
        bm.to_mesh(me)
        bm.free()
        for p in me.polygons:
            p.use_smooth = False
        ob = bpy.data.objects.get(self.name)
        if ob is None:
            ob = bpy.data.objects.new(self.name, me)
            coll = bpy.data.collections.get("Props")
            if coll is None:
                coll = bpy.data.collections.new("Props")
                bpy.context.scene.collection.children.link(coll)
            coll.objects.link(ob)
        else:
            ob.data = me
        ob.location = MAP.to_3x3() @ Vector(layout)
        ob.rotation_euler = (0, 0, 0)
        ob.scale = (1, 1, 1)
        tris = sum(len(p.vertices) - 2 for p in me.polygons)
        co = [v.co for v in me.vertices]
        dims = [round(max(c[i] for c in co) - min(c[i] for c in co), 2) for i in (0, 2, 1)]  # as Unity (x, y, z) extents
        print(f"{self.name}: {tris} tris, {len(me.vertices)} verts, size xyz {dims}, mats {self.mats}")
        return ob


# =============================================================================== models
# Each origin matches the pivot MountainBuilder places it at (see the comment on each).

def small_bird():
    """Origin = body centre; faces +Z. Sits in the net (TrappedBird.bird)."""
    M = Model("SmallBird", 11)
    M.blob((0, -0.01, -0.02), (0.19, 0.17, 0.23), "Bird", sub=1)
    M.blob((0, -0.05, 0.05), (0.15, 0.12, 0.16), "BirdLight", sub=1)
    M.blob((0, 0.14, 0.13), (0.135, 0.13, 0.135), "Bird", sub=1)
    M.tube([(0, 0.13, 0.24), (0, 0.115, 0.36)], [0.05, 0], "Beak", n=4)
    for s in (-1, 1):
        M.blob((s * 0.088, 0.17, 0.222), (0.028, 0.028, 0.028), "Eye", sub=1)
        M.blob((s * 0.17, 0.0, -0.04), (0.045, 0.1, 0.17), "BirdWing", sub=1, rot=(-15, 0, s * 12))
    M.box((0, 0.06, -0.27), (0.15, 0.03, 0.17), "BirdWing", rot=(25, 0, 0))
    M.tube([(0, 0.25, 0.1), (0, 0.33, 0.04)], [0.03, 0], "BirdWing", n=4)
    return M


def big_bird():
    """Origin = between the feet on the ground; faces +Z. Player rides at (0, 2.3, -0.2)."""
    M = Model("BigBird", 21)
    M.blob((0, 1.0, -0.05), (0.8, 0.62, 0.95), "Bird", sub=2, jit=0.03)
    M.blob((0, 0.92, 0.45), (0.6, 0.52, 0.5), "BirdLight", sub=2, jit=0.02)
    M.blob((0, 1.88, 0.74), (0.45, 0.43, 0.45), "Bird", sub=2, jit=0.02)
    M.tube([(0, 2.22, 0.66), (0, 2.42, 0.5), (0, 2.5, 0.3)], [0.1, 0.06, 0], "BirdWing", n=4)
    M.tube([(0, 1.84, 1.12), (0, 1.79, 1.56)], [0.16, 0], "Beak", n=4)
    for s in (-1, 1):
        M.blob((s * 0.3, 1.98, 1.04), (0.075, 0.075, 0.075), "Eye", sub=1)
        M.blob((s * 0.8, 1.12, -0.2), (0.17, 0.45, 0.78), "BirdWing", sub=2, jit=0.02, rot=(-12, 0, s * 8))
        M.tube([(s * 0.3, 0.5, 0.08), (s * 0.3, 0.03, 0.14)], 0.06, "Beak", n=4)
        M.box((s * 0.3, 0.03, 0.27), (0.26, 0.06, 0.34), "Beak")
    M.box((0, 1.12, -1.1), (0.62, 0.1, 0.72), "BirdWing", rot=(30, 0, 0))
    return M


def small_fish():
    """Origin = body centre; head +Z (StrandedFish.visual flips it belly-up). About 1.0 long."""
    M = Model("SmallFish", 31)
    M.scale = 1.25  # readable at game zoom
    body = M.lathe((0, 0, 0), [(0.34, 0, 0), (0.22, 0.1, 0.12), (0.06, 0.14, 0.16), (-0.12, 0.11, 0.13),
                               (-0.25, 0.05, 0.07), (-0.3, 0, 0)], "Fish", n=6)
    M.recolor(body, "FishBelly", lambda f: f.calc_center_median().y < -0.06)
    M.slab([(0, 0.0, -0.24), (0, 0.16, -0.46), (0, 0.0, -0.37), (0, -0.16, -0.46)], 0.03, "Fish", normal=(1, 0, 0))
    M.slab([(0, 0.12, 0.1), (0, 0.24, -0.04), (0, 0.1, -0.13)], 0.025, "FishFin", normal=(1, 0, 0))
    for s in (-1, 1):
        M.slab([(s * 0.1, -0.04, 0.09), (s * 0.21, -0.1, -0.04), (s * 0.1, -0.07, -0.02)], 0.02, "FishFin")
        M.blob((s * 0.1, 0.05, 0.17), (0.035, 0.035, 0.035), "Eye", sub=1)
    return M


def big_fish():
    """Origin = RideHelper root (half under water); head +Z. Player stands on the back at (0, 0.7, 0.2)."""
    M = Model("BigFish", 41)
    body = M.lathe((0, 0.3, 0), [(1.62, 0, 0), (1.3, 0.4, 0.3), (0.8, 0.7, 0.44), (0.1, 0.8, 0.48),
                                 (-0.6, 0.66, 0.4), (-1.15, 0.38, 0.25), (-1.45, 0.16, 0.12), (-1.55, 0, 0)],
                   "Fish", n=8)
    M.recolor(body, "FishBelly", lambda f: f.calc_center_median().y < 0.12)
    M.slab([(0, 0.3, -1.38), (0, 1.02, -2.25), (0, 0.36, -1.95), (0, -0.36, -2.2)], 0.12, "FishFin", normal=(1, 0, 0))
    M.slab([(0, 0.7, -0.4), (0, 1.12, -0.78), (0, 1.04, -1.02), (0, 0.6, -1.08)], 0.1, "FishFin", normal=(1, 0, 0))
    for s in (-1, 1):
        M.slab([(s * 0.6, 0.15, 0.55), (s * 1.15, -0.05, 0.1), (s * 0.98, 0.0, -0.08), (s * 0.6, 0.12, 0.12)],
               0.07, "FishFin")
        M.blob((s * 0.47, 0.52, 1.05), (0.14, 0.14, 0.14), "Net", sub=1)
        M.blob((s * 0.56, 0.53, 1.08), (0.08, 0.08, 0.08), "Eye", sub=1)
        M.tube([(s * 0.22, 0.18, 1.45), (s * 0.4, 0.08, 1.7), (s * 0.55, 0.0, 1.8)], [0.035, 0.025, 0.0], "FishFin", n=4)
    return M


def sapling():
    """Origin = ground at the stem (PlantingSpot.sprout, tree). About 1.5 tall."""
    M = Model("Sapling", 51)
    M.scale = 1.5  # readable at game zoom
    M.tube([(0, -0.02, 0), (0.02, 0.35, 0), (-0.01, 0.72, 0.01)], [0.045, 0.035, 0.025], "Trunk", n=5)
    M.blob((0, 0.82, 0), (0.27, 0.24, 0.27), "LeafLight", sub=1, jit=0.02)
    M.blob((0.13, 0.66, 0.07), (0.16, 0.14, 0.16), "Leaf", sub=1, jit=0.01)
    M.blob((-0.12, 0.7, -0.06), (0.14, 0.12, 0.14), "LeafLight", sub=1, jit=0.01)
    M.leaf((0.01, 0.3, 0), (0.8, 0.5, 0.2), "LeafLight", L=0.18, W=0.1, T=0.015)
    M.leaf((0.0, 0.42, 0), (-0.7, 0.55, -0.3), "Leaf", L=0.15, W=0.09, T=0.015)
    return M


def vine_sprout():
    """Origin = ground at the stem (PlantingSpot.sprout, vine). About 1.0 tall."""
    M = Model("VineSprout", 61)
    M.scale = 1.6  # readable at game zoom
    pts = [(0, -0.02, 0), (0.04, 0.14, 0.01), (-0.02, 0.28, 0), (0.03, 0.42, -0.01), (0.0, 0.53, 0.02)]
    M.tube(pts, [0.026, 0.024, 0.022, 0.018, 0.012], "VineStem", n=5)
    M.leaf(pts[1], (1, 0.6, 0.2), "LeafLight", L=0.17, W=0.11, T=0.015)
    M.leaf(pts[2], (-1, 0.7, 0.1), "LeafLight", L=0.17, W=0.11, T=0.015)
    M.leaf(pts[3], (0.6, 0.8, -0.4), "Vine", L=0.15, W=0.1, T=0.015)
    M.leaf(pts[4], (-0.3, 1, 0.3), "LeafLight", L=0.12, W=0.08, T=0.012)
    M.leaf((0.0, 0.05, 0), (-0.5, 0.3, 0.8), "Vine", L=0.14, W=0.09, T=0.015)
    return M


def grown_vine():
    """Origin = foot of the T3 cliff face at (16.5, 4, 9); the face is the local z = 0 plane, the
    cliff top is y = 2 (local z < 0). Covers x -1..1 like the greybox VineSheet."""
    M = Model("GrownVine", 71)
    rng = M.rng
    M.slab([(-0.95, 0.0, 0.04), (-0.6, 0.12, 0.04), (-0.2, 0.0, 0.04), (0.25, 0.15, 0.04), (0.7, 0.02, 0.04),
            (0.98, 0.1, 0.04), (1.0, 0.7, 0.04), (0.92, 1.3, 0.04), (1.0, 2.03, 0.04), (-1.0, 2.03, 0.04),
            (-0.92, 1.4, 0.04), (-1.0, 0.8, 0.04)], 0.08, "Vine", normal=(0, 0, 1))
    M.slab([(-1.0, 2.03, 0.08), (1.0, 2.03, 0.08), (0.95, 2.03, -0.3), (0.6, 2.03, -0.5), (0.1, 2.03, -0.4),
            (-0.4, 2.03, -0.55), (-0.9, 2.03, -0.35)], 0.06, "Vine", normal=(0, 1, 0))
    for i, x0 in enumerate((-0.75, -0.32, 0.12, 0.52, 0.85)):
        ph = rng.uniform(0, 6)
        pts = [(x0 + rng.uniform(-0.05, 0.05), 2.07, -0.38), (x0, 2.09, -0.05), (x0, 2.0, 0.13)]
        y = 1.8
        while y > 0.02:
            pts.append((x0 + 0.12 * math.sin(ph + y * 3.1), y, 0.13 + 0.03 * math.sin(ph * 2 + y * 5)))
            y -= 0.3
        M.tube(pts, 0.045, "VineStem", n=5)
        # leaves along the strand, alternating sides, lying on the wall and facing out (+Z)
        for k, p in enumerate(pts[2:]):
            for side in (-1, 1):
                if rng.random() < 0.25:
                    continue
                d = (side * rng.uniform(0.5, 0.9), rng.uniform(-0.6, 0.1), rng.uniform(0.1, 0.35))
                base = (p[0], p[1] + rng.uniform(-0.08, 0.08), p[2] + 0.04)
                M.leaf(base, d, "LeafLight" if rng.random() < 0.6 else "Leaf",
                       L=rng.uniform(0.26, 0.34), W=rng.uniform(0.17, 0.22), T=0.03, nrm=(0, 0.25, 1))
    for _ in range(12):
        base = (rng.uniform(-0.9, 0.9), 2.08, rng.uniform(-0.45, 0.02))
        a = rng.uniform(0, 2 * math.pi)
        M.leaf(base, (math.cos(a), 0.15, math.sin(a)), "LeafLight" if rng.random() < 0.5 else "Leaf",
               L=rng.uniform(0.24, 0.32), W=0.19, T=0.03, nrm=(0, 1, 0))
    return M


def fallen_tree():
    """Origin = top centre of the walkable Trunk collider, world (29.2, 2.35, 7.25). The terrace is at
    local y -0.35, the ravine spans local z -1.25..1.25. The log top stays flat at y 0 (walk surface)."""
    M = Model("FallenTree", 81)
    # rounded section; within the walk band (|x| <= 0.8, collider minus agent radius) it stays within 7 cm of y 0
    prof = [(0.45, 0.0), (0.85, -0.08), (1.12, -0.3), (1.2, -0.62), (1.1, -1.0), (0.78, -1.32), (0.3, -1.5),
            (-0.3, -1.5), (-0.78, -1.32), (-1.1, -1.0), (-1.2, -0.62), (-1.12, -0.3), (-0.85, -0.08), (-0.45, 0.0)]
    log = M.loft(prof, [(-1.84, 0.86, 0.04, 0), (-0.6, 0.92, -0.03, 0), (0.6, 0.97, 0.02, 0), (1.84, 1.0, 0, 0)],
                 "Trunk")
    M.recolor(log, "WoodLight", lambda f: abs(f.normal.z) > 0.9)  # cut ends
    # broken end towards the stump, splinters kept below the walk surface
    for x, y, L in ((-0.8, -0.35, 0.35), (0.85, -0.45, 0.45), (0.2, -1.2, 0.4), (-0.4, -1.0, 0.3)):
        M.tube([(x, y, 1.8), (x * 1.05, y + 0.05, 1.8 + L)], [0.22, 0], "WoodLight", n=4)
    # branch stubs over the ravine
    M.tube([(-1.05, -0.65, -0.8), (-1.55, -0.35, -0.6), (-1.8, -0.1, -0.55)], [0.13, 0.08, 0.0], "Trunk", n=5)
    M.tube([(1.05, -0.7, 0.75), (1.5, -0.5, 1.0)], [0.12, 0.0], "Trunk", n=5)
    M.leaf((-1.75, -0.12, -0.55), (-0.4, 0.6, 0.3), "LeafLight", L=0.3, W=0.2, T=0.03)
    # crown end: branches into the canopy lying on the back terrace (+X side, off the path)
    M.tube([(0.7, -0.45, -1.7), (1.5, -0.2, -2.5), (2.4, 0.2, -3.1)], [0.32, 0.22, 0.1], "Trunk", n=6)
    M.tube([(0.8, -0.7, -1.75), (1.7, -0.55, -3.0), (2.9, -0.15, -4.3)], [0.26, 0.18, 0.08], "Trunk", n=6)
    M.tube([(0.4, -0.5, -1.8), (0.9, -0.3, -2.8), (1.4, 0.0, -3.6)], [0.2, 0.13, 0.05], "Trunk", n=5)
    M.blob((2.6, 0.55, -3.25), (1.5, 0.9, 1.3), "Leaf", sub=2, jit=0.07)
    M.blob((3.2, 0.25, -4.65), (1.0, 0.7, 1.0), "LeafLight", sub=2, jit=0.06)
    M.blob((1.9, 0.3, -4.3), (0.9, 0.6, 0.8), "LeafLight", sub=2, jit=0.05)
    M.blob((3.4, 0.75, -2.55), (0.9, 0.6, 0.85), "LeafLight", sub=2, jit=0.05)
    M.blob((2.2, 1.15, -3.6), (0.7, 0.5, 0.7), "LeafLight", sub=1, jit=0.04)
    # stump where the tree once stood, world (30.8, 2, 10.4)
    st = M.tube([(1.6, -0.5, 3.15), (1.6, 0.1, 3.15)], [0.44, 0.38], "Trunk", n=7)
    M.recolor(st, "WoodLight", lambda f: f.normal.y > 0.9)
    for dx, dz, h in ((-0.12, -0.08, 0.28), (0.15, 0.1, 0.2), (0.05, -0.2, 0.16)):
        M.tube([(1.6 + dx, 0.08, 3.15 + dz), (1.6 + dx * 1.2, 0.08 + h, 3.15 + dz * 1.2)], [0.14, 0], "Trunk", n=4)
    for a in (20, 140, 260):
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        M.tube([(1.6 + ca * 0.25, -0.25, 3.15 + sa * 0.25), (1.6 + ca * 0.65, -0.4, 3.15 + sa * 0.65)],
               [0.16, 0.04], "Trunk", n=4)
    return M


def net():
    """Origin = TrappedBird net pivot (bird sits at local z -0.25); bulges towards +Z."""
    M = Model("Net", 91)

    def P(u, v):
        return (0.58 * u, 0.52 * v, 0.12 - 0.3 * (u * u + v * v))

    def strand(points):
        pts = [P(u, v) for u, v in points if u * u + v * v <= 1.25]
        if len(pts) >= 2:
            M.tube(pts, 0.014, "Net", n=4)

    steps = [i / 6 for i in range(-9, 10)]
    for c in (-1.5, -1.0, -0.5, 0.0, 0.5, 1.0, 1.5):
        strand([(t, t + c) for t in steps if abs(t) <= 1.1 and abs(t + c) <= 1.1])   # u - v = -c
        strand([(t, c - t) for t in steps if abs(t) <= 1.1 and abs(c - t) <= 1.1])   # u + v = c
    rim = [(1.1 * math.cos(a), 1.1 * math.sin(a)) for a in (math.radians(d) for d in range(0, 361, 20))]
    M.tube([P(u, v) for u, v in rim], 0.02, "Net", n=4)
    # loose ends hanging below
    for x in (-0.3, 0.05, 0.35):
        top = P(x / 0.58, -1.05)
        M.tube([top, (top[0] + 0.03, top[1] - 0.22, top[2] + 0.04), (top[0] - 0.02, top[1] - 0.38, top[2] + 0.02)],
               0.013, "Net", n=4)
    return M


def bush():
    """Origin = ground centre of the bush on T3, world (15, 6, 2). About 2.6 x 2.1 x 2.5."""
    M = Model("Bush", 101)
    M.blob((0, 0.75, 0), (1.15, 0.8, 1.12), "Leaf", sub=2, jit=0.06)
    M.blob((-0.55, 1.25, -0.2), (0.75, 0.65, 0.75), "Leaf", sub=2, jit=0.05)
    M.blob((0.5, 1.3, -0.3), (0.7, 0.6, 0.7), "LeafLight", sub=2, jit=0.05)
    M.blob((0.05, 1.68, 0.05), (0.6, 0.45, 0.6), "LeafLight", sub=2, jit=0.04)
    M.blob((0.72, 0.55, 0.58), (0.55, 0.5, 0.55), "LeafLight", sub=2, jit=0.04)
    M.blob((-0.78, 0.5, 0.55), (0.55, 0.45, 0.55), "Leaf", sub=2, jit=0.04)
    return M


def bridge():
    """Origin = deck top centre, world (32, 0.1, 24). Deck 4 wide (X) x 9 long (Z), top at y 0."""
    M = Model("Bridge", 111)
    rng = M.rng
    for i in range(18):
        z0 = -4.5 + i * 0.5
        xa, xb = -2.0 + rng.uniform(0, 0.12), 2.0 - rng.uniform(0, 0.12)
        top = -rng.uniform(0, 0.015)
        M.box(((xa + xb) / 2, top - 0.06, z0 + 0.25), (xb - xa, 0.12, 0.45),
              "Wood" if rng.random() < 0.6 else "WoodLight", rot=(0, rng.uniform(-1.5, 1.5), 0))
    for s in (-1, 1):
        M.box((s * 1.3, -0.24, 0), (0.24, 0.24, 9.0), "WoodDark")
        for z in (-3.5, -1.2, 1.2, 3.5):
            M.box((s * 1.3, -0.8, z), (0.22, 1.3, 0.22), "WoodDark")
        for z in (-3.5, -1.75, 0.0, 1.75, 3.5):
            M.box((s * 1.92, 0.16, z), (0.16, 1.12, 0.16), "WoodDark")
            M.box((s * 1.92, 0.75, z), (0.2, 0.06, 0.2), "Wood")
        M.box((s * 1.92, 0.66, 0), (0.1, 0.1, 7.2), "Wood")
        M.box((s * 1.92, 0.36, 0), (0.06, 0.07, 7.1), "WoodLight")
    return M


def rubble_slope():
    """Origin = low front edge centre. Fits the greybox rubble stairs: 3 wide (X) x 1.6 deep, climbing
    2 m towards -Z in 4 steps of 0.4 x 0.5. Rock tops sit on the step tops (the walkable colliders)."""
    M = Model("RubbleSlope", 121)
    rng = M.rng
    keys = ["Rubble", "Rubble", "Rock", "Rock", "Stone"]
    # sloped scree core hidden under the treads (inner step corners lie on y = -1.25 z)
    core = []
    for s in (-1, 1):
        core += [(s * 1.5, -0.1, 0.05), (s * 1.6, -0.1, -1.62), (s * 1.35, 1.7, -1.62), (s * 1.38, 1.32, -1.3),
                 (s * 1.45, 0.39, -0.55)]
    M.hull(core, "Rubble")
    # irregular stone treads, tops on the step tops
    for k in range(4):
        top = (k + 1) * 0.5
        za, zb = -(k + 1) * 0.4 - 0.05, -k * 0.4 + 0.05
        cuts = [-1.48, -0.5 + rng.uniform(-0.2, 0.2), 0.5 + rng.uniform(-0.2, 0.2), 1.48]
        for a, b in zip(cuts, cuts[1:]):
            h = 0.62 - rng.uniform(0, 0.04)
            M.rock(((a + b) / 2, top - 0.6, (za + zb) / 2), (b - a + 0.04, h, zb - za), rng.choice(keys),
                   chamfer=rng.uniform(0.18, 0.3), jit=0.03, seg=7)
    # rounded boulders spilling down both sides and at the foot (no colliders: purely visual)
    for s in (-1, 1):
        for z in (0.05, -0.5, -1.05):
            hz = 0.3 - 1.25 * z
            sz = rng.uniform(0.55, 0.75)
            M.rock((s * rng.uniform(1.45, 1.6), max(-0.1, hz - 0.9), z), (sz, sz * 0.8, sz * 0.9),
                   rng.choice(keys), chamfer=0.45, jit=0.06, flat_top=False, seg=6)
    for x, z, s in ((-1.1, 0.3, 0.34), (0.3, 0.38, 0.26), (1.05, 0.25, 0.3), (-0.45, 0.55, 0.18), (1.75, 0.5, 0.24),
                    (-1.8, 0.6, 0.2)):
        M.rock((x, -0.05, z), (s, s * 0.55, s * 0.9), rng.choice(keys), chamfer=0.4, jit=0.05, flat_top=False, seg=6)
    for x, z in ((-0.9, -1.85), (0.8, -1.8)):
        M.rock((x, 1.95, z), (0.3, 0.14, 0.26), "Rubble", chamfer=0.4, jit=0.05, flat_top=False, seg=6)
    return M


def stepping_stone():
    """Unit boulder: footprint x/z -0.5..0.5, bottom y 0, flat top y 1. MountainBuilder scales it to each
    StoneFord collider box."""
    M = Model("SteppingStone", 131)
    rng = M.rng
    pts = []
    for h, s in ((0.0, 0.8), (0.4, 1.0), (0.78, 0.96), (0.93, 0.8), (1.0, 0.58)):
        off = rng.uniform(0, 1)
        for k in range(7):
            a = off + 2 * math.pi * k / 7
            pts.append((0.5 * s * math.cos(a) * rng.uniform(0.8, 1.0), h if h in (0.0, 1.0) else h + rng.uniform(-0.05, 0.05),
                        0.5 * s * math.sin(a) * rng.uniform(0.8, 1.0)))
    faces = M.hull(pts, "Rubble")
    M.recolor(faces, "Stone", lambda f: f.normal.y > 0.55)
    return M


def pine_tree():
    """Origin = ground at the trunk. Matches the greybox decor Tree at scale 1 (about 3.2 tall)."""
    M = Model("PineTree", 141)
    M.tube([(0, -0.05, 0), (0, 1.0, 0)], [0.18, 0.14], "Trunk", n=6)
    for y0, r, h, key, ph in ((0.75, 0.9, 1.35, "Leaf", 0.0), (1.45, 0.72, 1.2, "Leaf", 0.4),
                              (2.1, 0.5, 1.1, "Leaf", 0.8)):
        M.tube([(0, y0, 0), (0, y0 + h, 0)], [r, 0], key, n=7, phase=ph)
    return M


def rock():
    """Origin = centre. Matches the greybox Rock cube (1.2 x 0.7 x 1.0) at scale 1."""
    M = Model("Rock", 151)
    faces = M.rock((0, -0.35, 0), (1.3, 0.75, 1.1), "Rubble", chamfer=0.45, jit=0.06, flat_top=False, seg=7)
    M.recolor(faces, "Stone", lambda f: f.normal.y > 0.75)
    return M


BUILDERS = [small_bird, big_bird, small_fish, big_fish, sapling, vine_sprout, grown_vine, fallen_tree,
            net, bush, bridge, rubble_slope, stepping_stone, pine_tree, rock]

# viewing layout in the .blend only (Unity space); exports always zero the location
LAYOUT = {"SmallBird": (-6, 0, 6), "BigBird": (-3, 0, 6), "SmallFish": (-6, 0, 3), "BigFish": (0, 0, 6),
          "Sapling": (-6, 0, 0), "VineSprout": (-5, 0, 0), "GrownVine": (-3, 0, 0), "FallenTree": (3, 0, 0),
          "Net": (-6, 0, 9), "Bush": (-3, 0, 9), "Bridge": (12, 0, 4), "RubbleSlope": (0, 0, -6),
          "SteppingStone": (4, 0, -6), "PineTree": (7, 0, -6), "Rock": (10, 0, -6)}


def build(names=None):
    out = []
    for b in BUILDERS:
        M = b()
        if names and M.name not in names:
            M.bm.free()
            continue
        out.append(M.finish(LAYOUT.get(M.name, (0, 0, 0))))
    return out


def export(names=None):
    os.makedirs(FBX_DIR, exist_ok=True)
    for ob in [o for o in bpy.data.collections["Props"].objects if o.type == "MESH"]:
        if names and ob.name not in names:
            continue
        loc = ob.location.copy()
        ob.location = (0, 0, 0)
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.context.view_layer.update()
        bpy.ops.export_scene.fbx(filepath=os.path.join(FBX_DIR, ob.name + ".fbx"), use_selection=True,
                                 object_types={"MESH"}, global_scale=1.0, apply_unit_scale=True,
                                 apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                                 bake_space_transform=True, mesh_smooth_type="FACE", use_triangles=True,
                                 add_leaf_bones=False, bake_anim=False)
        ob.location = loc
        print("exported", ob.name)


if __name__ == "__main__":
    build(globals().get("ONLY"))
