# IMPOSSIBLE LAB — 部品キットの CAD 設計を書くための小さな道具（2026-12-22、D-103）
# ここで書いた設計は Partdown（Claude の 3D Builds の CAD 言語）のファイルになる。立体を作るのは 3D Builds の CAD。
#
# 向き：X 右、Y 奥（前は -Y）、Z 上、単位 mm。原点は部品の真ん中。大きさはカタログと同じ順（幅・高さ・奥行き）。
# 面の名前と、その面に垂直な座標（lo〜hi の範囲で押し出す・切る）：
#   'z' 上向き（図の座標は x, y。範囲は z）  'f' 前向き（図の座標は x, z。範囲は前への距離 = -y）  'x' 右向き（図の座標は y, z。範囲は x）
import math

KITS = []

MATS = {   # 名前 → (Blender の素材, 3D Builds での色)
    'white': ('MAT_White', '#e6e8e8'), 'dark': ('MAT_Dark', '#3a4048'), 'metal': ('MAT_Metal', '#b4bac2'),
    'rubber': ('MAT_Rubber', '#202327'), 'blue': ('MAT_Blue', '#2f9be0'), 'orange': ('MAT_Orange', '#f0932b'),
    'glass': ('MAT_Glass', '#9fc6dd'), 'screen': ('MAT_Screen', '#12283f'), 'light': ('MAT_LightWhite', '#fbfbf6'),
    'copper': ('MAT_Copper', '#b8703c'), 'brass': ('MAT_Brass', '#c9a24c'), 'pcb': ('MAT_Pcb', '#1d5a44'),
    'red': ('MAT_WireRed', '#a5281f'), 'cell': ('MAT_SolarCell', '#16233f'), 'clear': ('MAT_PartClear', '#cfe3ea'),
    'soil': ('MAT_Soil', '#3b2c22'), 'leaf': ('MAT_Leaf', '#4f8a3c'), 'cloth': ('MAT_Cloth', '#39424f'), 'gray': ('MAT_Gray', '#8b9198'),
    'paper': ('MAT_Paper', '#efeee8'),       # 光らない白（ラベル・糸・布・紙）。light は光る所だけに使う
    'wood': ('MAT_Wood', '#b58a5a'), 'foam': ('MAT_Foam', '#d8d2be'),
    # 実験の道具（j_props.py）
    'carton': ('MAT_Carton', '#b08a5e'), 'tape': ('MAT_Tape', '#a8834f'), 'yellow': ('MAT_Yellow', '#e6b01e'), 'water': ('MAT_Water', '#9db8c4'), 'stain': ('MAT_Stain', '#6a4a2c'),
}


def n(v):
    s = f"{v:.4f}".rstrip('0').rstrip('.')
    return '0' if s in ('-0', '') else s


def pt(p):
    return '[' + ', '.join(n(c) for c in p) + ']'


def pts(ps):
    return '[' + ', '.join(pt(p) for p in ps) + ']'


# ---- 図の形（文字列で返す） ----
def R(w, h, x=0, y=0, r=0, turn=0):
    """四角（幅・高さ・中心・角の丸み）。"""
    s = f"rect({n(w)}, {n(h)}, center: [{n(x)}, {n(y)}]"
    if r:
        s += f", corner: {n(min(r, w / 2 - 0.01, h / 2 - 0.01))}" if not isinstance(r, (list, tuple)) else f", corner: [{', '.join(n(c) for c in r)}]"
    if turn:
        s += f", turn: {n(turn)} deg"
    return s + ")"


def B(x0, x1, y0, y1, r=0):
    """四角（左・右・下・上で指定）。"""
    return R(x1 - x0, y1 - y0, (x0 + x1) / 2, (y0 + y1) / 2, r)


def C(d, x=0, y=0):
    return f"circle(d: {n(d)}, center: [{n(x)}, {n(y)}])"


def S(a, b, w, w2=None):
    """長穴（両端が丸い）。"""
    return f"slot(from: {pt(a)}, to: {pt(b)}, width: {n(w)}" + (f", end_width: {n(w2)}" if w2 else "") + ")"


def P(ps, r=0):
    c = f", corner: {n(r)}" if r and not isinstance(r, (list, tuple)) else f", corner: [{', '.join(n(c) for c in r)}]" if r else ""
    return f"polygon({pts(ps)}{c})"


def NG(k, across, x=0, y=0, turn=0):
    s = f"ngon({k}, across: {n(across)})"
    if turn:
        s = f"turn({s}, {n(turn)} deg)"
    return f"move({s}, by: [{n(x)}, {n(y)}])" if x or y else s


def EL(w, h, x=0, y=0):
    return f"move(ellipse({n(w)}, {n(h)}), by: [{n(x)}, {n(y)}])" if x or y else f"ellipse({n(w)}, {n(h)})"


def T(s, h, x=0, y=0, stroke=None, font='sans'):
    f = f"stroke: {n(stroke)}" if stroke else f"font: {font}"
    return f'text("{s}", height: {n(h)}, {f}, at: [{n(x)}, {n(y)}], align: center)'


def ST(ps, w):
    return f"stroke({pts(ps)}, width: {n(w)})"


def rep(s, ps):
    return f"repeat({s}, at: {pts(ps)})"


def spin(s, k, step=None):
    return f"spin({s}, count: {k}" + (f", step: {n(step)} deg)" if step else ")")


def mv(s, x, y):
    return f"move({s}, by: [{n(x)}, {n(y)}])"


def tn(s, a):
    return f"turn({s}, {n(a)} deg)"


def ringp(k, d, a0=0, x=0, y=0):
    return [(x + d / 2 * math.cos(math.radians(a0 + 360 * i / k)), y + d / 2 * math.sin(math.radians(a0 + 360 * i / k))) for i in range(k)]


def gridp(nx, ny, sx, sy, x=0, y=0):
    return [(x + (i - (nx - 1) / 2) * sx, y + (j - (ny - 1) / 2) * sy) for i in range(nx) for j in range(ny)]


def corners(a, b, x=0, y=0):
    return [(x + sx * a, y + sy * b) for sx in (-1, 1) for sy in (-1, 1)]


# ---- やわらかい形（3D Builds の sculpt。溶け合う玉・手足・板。靴・人など。2026-12-25） ----
def _v(v):
    return '[' + ', '.join(_v(c) if isinstance(c, (list, tuple)) else n(c) for c in v) + ']' if isinstance(v, (list, tuple)) else n(v)


def _o(k):
    turn = k.pop('turn', None)
    s = ''.join(f", {a}: {'true' if b is True else _v(b)}" for a, b in k.items() if b is not None)
    return s + (f", turn: [{', '.join(n(c) + ' deg' for c in turn)}]" if turn else '')


def ball(at, d, **k):
    return f"ball({_v(at)}, d: {_v(d)}{_o(k)})"


def limb(through, d, **k):
    """玉が曲線に沿って動いた跡。d は点ごとに、1 つの直径か [x, y, z]。"""
    return f"limb({_v(through)}, d: {_v(d)}{_o(k)})"


def slab(shape, thick, on='xy', round=0, **k):
    return f"slab({shape}, {n(thick)}, on: {on}" + (f", round: {n(round)}" if round else '') + _o(k) + ")"


def melt(items, **k):
    return "group([" + ', '.join(items) + "]" + _o(k) + ")"


def lift(shape, by, blend=2, **k):
    """面を持ち上げる（by が負なら、へこませる）。"""
    return f"raise({shape}, by: {n(by)}, blend: {n(blend)}{_o(k)})"


def carve(shape, blend=.5, **k):
    return f"cut({shape}, blend: {n(blend)}{_o(k)})"


PLANE = {'z': 'xy', 'f': 'xz', 'x': 'yz'}


class Body:
    def __init__(self, kit, name, mat, sub='', flat='', q=1.0):
        self.q = q            # 曲面の粗さの倍率（1 より小さいと細かい。大きな丸い縁に使う）
        self.flat = flat      # 薄い印刷の文字など、この向きの面だけを残す
        self.kit, self.child, self.mat, self.lines, self.k = kit, name, mat, [], 0
        self.organic = 0      # sculpt で作った部位の三角形の数
        self.name = name + ('.' + sub if sub else '')      # 同じ子に入れる部位を分けて書くとき（子の名前.部位）

    def _id(self, p):
        self.k += 1
        return f"{p}{self.k}"

    def raw(self, s):
        self.lines.append(s)
        return self

    def paste(self, path):
        """書いてある Partdown（部品1つ）の中身をそのまま入れる。"""
        for l in open(path, encoding='utf-8').read().splitlines()[2:-1]:
            if not l.strip().startswith(('material', 'color', 'made by', 'or made by', 'frame base')):
                self.lines.append(l[2:])
        return self

    def _sketch(self, plane, off, shape):
        sk = self._id('s')
        shape = shape if isinstance(shape, str) else ' + '.join(shape)
        self.raw(f"sketch {sk} on {PLANE.get(plane, plane)}({n(off)}) {{ a = {shape} }}")
        return sk

    def add(self, plane, lo, hi, shape, e=0, s=0, ec=0, sc=0, draft=0):
        """範囲 lo〜hi に押し出す。e/s は終わり・始まりの縁の丸み、ec/sc は面取り。"""
        sk = self._sketch(plane, lo, shape)
        f = self._id('b')
        self.raw(f"{f} = extrude({sk}, {n(hi - lo)}" + (f", draft: {n(draft)} deg" if draft else "") + ")")
        for v, op, side in ((e, 'fillet', 'end'), (s, 'fillet', 'start'), (ec, 'chamfer', 'end'), (sc, 'chamfer', 'start')):
            if v:
                self.raw(f"{self._id('r')} = {op}(edges({f}.{side}, {f}.sides), {n(v)})")
        self.last = f
        return self

    def sub(self, plane, lo, hi, shape, draft=0):
        """範囲 lo〜hi を切り取る。"""
        sk = self._sketch(plane, hi, shape)
        f = self._id('c')
        self.raw(f"{f} = cut({sk}, depth: {n(hi - lo)}" + (f", draft: {n(draft)} deg" if draft else "") + ")")
        self.last = f
        return self

    def _profile(self, ax, prof, at, r):
        """回転体の断面。prof は (半径, 軸の向きの位置) の並び。"""
        a, b = at
        c = ""
        if r:
            c = f", corner: {n(r)}" if not isinstance(r, (list, tuple)) else f", corner: [{', '.join(n(v) for v in r)}]"
        if ax == 'z':      # 軸は (x=a, y=b) を通る縦
            return f"xz({n(-b)})", f"polygon({pts([(a + q, z) for q, z in prof])}{c})", f"axis: y" + (f", at: {n(a)}" if a else "")
        if ax == 'f':      # 軸は (x=a, z=b) を通る前後
            return f"xy({n(b)})", f"polygon({pts([(a + q, -z) for q, z in prof])}{c})", f"axis: y" + (f", at: {n(a)}" if a else "")
        return f"xy({n(b)})", f"polygon({pts([(z, a + q) for q, z in prof])}{c})", f"axis: x" + (f", at: {n(a)}" if a else "")   # 軸は (y=a, z=b) を通る左右

    def rev(self, ax, prof, at=(0, 0), r=0, cut=False, angle=0):
        pl, sh, axis = self._profile(ax, prof, at, r)
        sk = self._id('s')
        self.raw(f"sketch {sk} on {pl} {{ a = {sh} }}")
        f = self._id('c' if cut else 'b')
        self.raw(f"{f} = {'cut' if cut else 'revolve'}({sk}, {axis}" + (f", angle: {n(angle)} deg" if angle else "") + ")")
        self.last = f
        return self

    def cyl(self, ax, d, lo, hi, at=(0, 0), e=0, s=0, ec=0, sc=0):
        """円柱。at は面の中の中心（z:(x,y)、f:(x,z)、x:(y,z)）。"""
        return self.add(ax, lo, hi, C(d, *at), e=e, s=s, ec=ec, sc=sc)

    def tube(self, along, d, bend=0, wall=0):
        bend = max(bend, d * .55) if bend else 0      # 曲げの半径は太さの半分より大きく
        f = self._id('t')
        self.raw(f"{f} = tube(along: {pts(along)}, d: {n(d)}" + (f", bend: {n(bend)}" if bend else "") + (f", wall: {n(wall)}" if wall else "") + ")")
        return self

    def curve(self, through, d):
        f = self._id('t')
        self.raw(f"{f} = tube(along: spline({pts(through)}), d: {n(d)})")
        return self

    def helix(self, d, pitch, turns, wire, at=(0, 0, 0), z=(0, 0, 1), x=(1, 0, 0), left=False):
        f = self._id('t')
        self.raw(f"{f} = tube(along: helix(d: {n(d)}, pitch: {n(pitch)}, turns: {n(turns)}, about: place(origin: {pt(at)}, z: {pt(z)}, x: {pt(x)})" + (", hand: left" if left else "") + f"), d: {n(wire)})")
        return self

    def loft(self, sections):
        """sections = [(z, 形)]。角の数をそろえる。"""
        names = [self._sketch('z', z, s) for z, s in sections]
        f = self._id('b')
        self.raw(f"{f} = loft([{', '.join(names)}])")
        self.last = f
        return self

    def loftcut(self, sections):
        """loft の形を切り取る（皿・鉢・布の内側など）。"""
        names = [self._sketch('z', z, s) for z, s in sections]
        f = self._id('c')
        self.raw(f"{f} = cut(loft: [{', '.join(names)}])")
        self.last = f
        return self

    def sculpt(self, items, blend=4, detail=1.0, tris=1500, lets=()):
        """溶け合う形で作る。できるのは三角形の形なので、STL で取り出して tris まで減らす（build.py）。lets は [(名前, 形)]。"""
        self.organic = tris
        for a, b in lets:
            self.raw(f"let {a} = formula(is: {b})")
        return self.raw(f"{self._id('m')} = sculpt([" + ', '.join(items) + f"], blend: {n(blend)}, detail: {n(detail)})")

    def fil(self, what, r):
        return self.raw(f"{self._id('r')} = fillet({what}, {n(r)})")

    def cha(self, what, r):
        return self.raw(f"{self._id('r')} = chamfer({what}, {n(r)})")

    def screws(self, plane, at_n, ps, d, h=None, slot=True):
        """なべ頭のねじ（十字のくぼみ付き）。at_n は座面の位置。"""
        h = h or d * 0.32
        self.add(plane, at_n - 0.3, at_n + h, rep(C(d), ps), e=min(h * 0.6, d * 0.2))
        if slot:
            self.sub(plane, at_n + h * 0.45, at_n + h + 0.1, [rep(R(d * 0.58, d * 0.15), ps), rep(R(d * 0.15, d * 0.58), ps)])
        return self


class Kit:
    """1つのキット。size はカタログの順（幅・高さ・奥行き mm）。
    stretch：大きさの違う品番で伸ばしてよい範囲（設計の座標、x・y・z）。範囲の外は形の比率を保つ。u は比率を決める向き。"""

    def __init__(self, key, w, h, d, tris=3000, u='xyz', x=None, y=None, z=None, lie=False, own=False):
        self.own = own      # 本体もキットの素材のまま（部品の素材の色で塗らない）
        self.lie = lie      # 設計の上（+Z）を前に向けて寝かせる
        self.key, self.size, self.tris, self.bodies = key, (w, h, d), tris, []
        self.u, self.sx, self.sy, self.sz = u, x, y, z
        self.dz = 0         # 書き出すときに上下へずらす量（設計の原点が高さの真ん中に無いとき）
        KITS.append(self)

    def body(self, name='', mat='white', sub='', flat='', q=1.0):
        b = Body(self, name, mat, sub, flat, q)
        self.bodies.append(b)
        return b

    # ---- 書き出し ----
    def fname(self, b):
        return 'k_' + (b.name.lower().replace('.', '_') or 'main')

    @property
    def folder(self):
        return self.key.replace('@', '~')

    def files(self):
        out = {}
        for b in self.bodies:
            title = f"{self.key}{'__' + b.name if b.name else ''}"
            out[self.fname(b) + '.part.txt'] = "partdown 2\npart \"%s\" {\n  color \"%s\"\n%s\n  frame base = place(origin: [0, 0, 0], z: [0, 0, 1])\n}\n" % (
                title, MATS[b.mat][1], '\n'.join('  ' + l for l in b.lines))
        names = [self.fname(b) for b in self.bodies if not b.organic]
        out['main.asm.txt'] = "partdown 2\nassembly \"%s\" {\n%s\n%s\n}\n" % (
            'ASM ' + self.key, '\n'.join(f'  use {m} = part("{m}.part")' for m in names),
            '\n'.join(f'  joint j_{m} = fixed(world, {m}.base, same_way: true)' for m in names))
        out['design.json'] = '{"v": 1, "title": "%s", "units": "engineering"}\n' % self.key
        return out
