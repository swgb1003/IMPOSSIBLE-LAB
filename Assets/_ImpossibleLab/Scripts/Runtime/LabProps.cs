using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImpossibleLab
{
    /// <summary>
    /// 実験で使う道具（障害物・坂・荷物・棚・計器など）の見た目（2026-12-24、D-106）。
    /// 実験の計算と同じ寸法で置いた箱・円柱を、名前で CAD の形（KIT_prop_*。ArtSource/cad/part_kit/designs/j_props.py）に替える。
    /// 位置・大きさ・名前・動かし方は変えない。キットに形が無ければ、箱・円柱のまま。
    /// </summary>
    public static class LabProps
    {
        static readonly Dictionary<string, (string type, string shape)> Look = new Dictionary<string, (string, string)>
        {
            ["Obstacle"] = ("prop_drum", "cylinder"), ["Target"] = ("prop_target", "cylinder"), ["Slope"] = ("prop_ramp", "box"),
            ["Payload"] = ("prop_crate", "box"), ["ConveyItem"] = ("prop_crate", "box"), ["SpinItem"] = ("prop_crate", "box"), ["SeatLoad"] = ("prop_crate", "box"),
            ["Puddle"] = ("prop_pool", "cylinder"), ["Step"] = ("prop_platform", "box"),
            ["StartPad"] = ("prop_pad", "cylinder"), ["GoalPad"] = ("prop_pad", "cylinder"), ["DropPad"] = ("prop_pad", "cylinder"), ["Corner"] = ("prop_pad", "cylinder"),
            ["ViewerSpot"] = ("prop_pad", "cylinder"), ["BreezeBase"] = ("prop_pad", "cylinder"),
            ["Garden"] = ("prop_soil", "box"), ["GardenEdge"] = ("prop_board", "box"), ["FloorEdge"] = ("prop_strip", "box"), ["RoomLine"] = ("prop_tape", "box"), ["RouteDot"] = ("prop_dot", "box"),
            ["BreezeTarget"] = ("prop_windmeter", "cylinder"), ["ViewerEye"] = ("prop_eyestand", "cylinder"),
            ["PhoneStand"] = ("prop_pole", "cylinder"), ["RoomMeterPole"] = ("prop_pole", "cylinder"), ["Phone"] = ("prop_phone", "box"), ["Wall"] = ("prop_partition", "box"),
            ["Floor"] = ("prop_floor", "box"), ["Debris"] = ("prop_crumb", "box"), ["Stain"] = ("prop_stain", "cylinder"),
            ["RoomMeter"] = ("prop_airmeter", "cylinder"), ["Scale"] = ("prop_scale", "box"), ["Bowl"] = ("prop_bowl", "cylinder"),
            ["Shelf"] = ("prop_shelf", "box"), ["HoistPost"] = ("prop_column", "cylinder"), ["SlopeLeg"] = ("prop_column", "cylinder"), ["HoistPulley"] = ("gear", "cylinder"),
            ["BagBottom"] = ("prop_bag", "box"), ["BagWall"] = ("prop_bag", "box"), ["HumanTrash"] = ("prop_paper", "sphere"),
            ["Seat"] = ("prop_chairseat", "box"), ["Back"] = ("prop_chairback", "box"), ["Leg"] = ("prop_chairleg", "box"),
            // 分野の実験 15 種類の道具（2026-12-25、designs/t_props2.py）
            ["Table"] = ("prop_table", "box"), ["Basin"] = ("prop_basin", "box"), ["BasinWater"] = ("prop_water", "box"), ["Jar"] = ("prop_jar", "cylinder"), ["Liquid"] = ("prop_liquid", "cylinder"),
            ["Blower"] = ("prop_blower", "box"), ["Book"] = ("prop_book", "box"), ["Ammeter"] = ("prop_ammeter", "box"), ["Speaker"] = ("prop_speaker", "box"), ["Shirt"] = ("prop_shirt", "box"),
            ["PlantPot"] = ("prop_plant", "cylinder"), ["Cat"] = ("prop_cat", "box"), ["LiftBox"] = ("prop_crate", "box"), ["TakeItem"] = ("prop_crate", "box"),
        };

        /// <summary>作ったばかりの箱・円柱・球（大きさは入っている）に、名前に合う形を着せる。</summary>
        public static void Dress(GameObject go, LabAssets assets)
        {
            if (go == null || assets == null) return;
            var size = go.transform.localScale;
            string type, shape;
            if (go.name == "HoistBeam") { type = Mathf.Abs(size.z) > Mathf.Abs(size.x) ? "prop_beamz" : "prop_beam"; shape = "box"; }
            else if (go.name == "BowlRim") { type = "prop_bowl"; shape = "cylinder"; }
            else if (Look.TryGetValue(go.name, out var l)) (type, shape) = l;
            else return;
            var kit = PartKitLibrary.Find(assets, type, shape, null, type == "gear" ? "gear-pulley" : null);
            if (kit == null || kit.Fit == null || !kit.Key.StartsWith("KIT_" + type + "_", System.StringComparison.Ordinal)) return;
            var main = go.GetComponent<MeshRenderer>();
            if (go.name == "BowlRim") { main.enabled = false; return; } // 皿の縁は、皿の形に入っている
            bool tall = shape == "cylinder";
            // 影は、床から立っている物だけ（床に敷いた物まで描くと重い）
            bool shadow = Mathf.Abs(size.y) * (tall ? 2f : 1f) > 0.05f;
            go.GetComponent<MeshFilter>().sharedMesh = ProductLook.Sized(kit.Mesh, size, tall, kit.Fit);
            if (kit.Fit.Own && kit.Material != null) main.sharedMaterial = kit.Material;
            Cast(main, shadow);
            foreach (var x in kit.Extras)
            {
                var part = new GameObject(x.Name);
                part.transform.SetParent(go.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = ProductLook.Sized(x.Mesh, size, tall, kit.Fit);
                var r = part.AddComponent<MeshRenderer>();
                r.sharedMaterial = x.IsAccent || x.Material == null ? assets.AccentBlue : x.Material;
                Cast(r, shadow && x.Mesh.vertexCount > 60);
            }
        }

        /// <summary>形の名前（KIT_prop_*）から、実験場に置く道具を 1 つ作る（画像での確かめ用）。大きさは設計のまま。</summary>
        public static GameObject Sample(string key, LabAssets assets, Transform parent, Vector3 size)
        {
            string name = key.StartsWith("KIT_prop_beam", System.StringComparison.Ordinal) ? "HoistBeam" : null;
            foreach (var kv in Look) if (name == null && key == $"KIT_{kv.Value.type}_{kv.Value.shape}") name = kv.Key;
            if (name == null) return null;
            bool tall = key.EndsWith("_cylinder", System.StringComparison.Ordinal);
            var go = GameObject.CreatePrimitive(tall ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(size.x, size.y * (tall ? 0.5f : 1f), size.z);
            go.GetComponent<Renderer>().sharedMaterial = name == "Obstacle" ? assets.AccentOrange : assets.AccentBlue;
            Dress(go, assets);
            return go;
        }

        static void Cast(Renderer r, bool on)
        {
            bool clear = r.sharedMaterial != null && r.sharedMaterial.renderQueue >= (int)RenderQueue.Transparent;
            r.shadowCastingMode = on && !clear ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
