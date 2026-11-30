using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>発明DNA（仕様5章）。AI出力・保存データはすべて DnaValidator を通してから本型になる。</summary>
    public sealed class InventionDna
    {
        /// <summary>
        /// 2 = タグ・取り付け位置・部品の形と素材・機能対応表（docs/GENERAL_INVENTION_DESIGN.md 2章）。
        /// 3 = 動作プログラム（program）と部品の関節（parts[].joint）を任意で追加（仕様 28・30.1）。1・2 は読み込み時に変換する。
        /// </summary>
        public const int CurrentSchemaVersion = 3;

        public int SchemaVersion = CurrentSchemaVersion;
        public string Id = "";
        public string Name = "";
        /// <summary>分類タグ（1〜3個、LabCatalog.Tags）。</summary>
        public List<string> Tags = new List<string>();
        /// <summary>取り付け位置（LabCatalog.Mounts）。</summary>
        public string Mount = "fixed";
        /// <summary>要望ごとに、どの機能ブロックで実現・検証するか、検証できるか。</summary>
        public List<FunctionNeed> FunctionMap = new List<FunctionNeed>();

        /// <summary>
        /// 実験場の選択に使う旧カテゴリ（protection / carrier / mobility）。タグのうち最初に見つかったもの。
        /// 組み立て式の実験（週4〜）に移るまでの互換用。設定するとタグの先頭に入る。
        /// </summary>
        public string Category
        {
            get => Tags.FirstOrDefault(t => t == "protection" || t == "carrier" || t == "mobility") ?? "";
            set
            {
                Tags.RemoveAll(t => t == "protection" || t == "carrier" || t == "mobility");
                if (!string.IsNullOrEmpty(value)) Tags.Insert(0, value);
            }
        }
        public string Purpose = "";
        /// <summary>製品の概要（誰が・どんな場面で・どう使うか）。説明の表示だけに使う（任意）。</summary>
        public string Overview = "";
        /// <summary>使う場面のタグ（LabCatalog.Scenes、0〜3個、任意）。空なら機能のタグから仮に決める（SceneTags.Of）。</summary>
        public List<string> Scenes = new List<string>();
        /// <summary>使う人（短い文、任意）。例：両手がふさがったまま雨の中を歩く人。</summary>
        public string Users = "";
        public string Mode = LabModes.Dream;
        /// <summary>外観プリセットID（LabCatalog.Appearances）。性能には影響しない。</summary>
        public string Appearance = LabCatalog.DefaultAppearance;
        public List<PartSpec> Parts = new List<PartSpec>();
        public List<BehaviorSpec> Behaviors = new List<BehaviorSpec>();
        public InventionConstraints Constraints = new InventionConstraints();
        public int Revision = 1;
        public int? ParentRevision;
        /// <summary>動作プログラム（任意。仕様 28）。</summary>
        public MotionProgram Program;

        public PartSpec FindPart(string id) => Parts.Find(p => p.Id == id);
        public BehaviorSpec FindBehavior(string type) => Behaviors.Find(b => b.Type == type);

        public float GetParameter(string behaviorType, string parameter, float fallback)
        {
            var b = FindBehavior(behaviorType);
            return b != null && b.Parameters.TryGetValue(parameter, out var v) ? v : fallback;
        }

        public InventionDna Clone()
        {
            var c = (InventionDna)MemberwiseClone();
            c.Parts = Parts.ConvertAll(p => p.Clone());
            c.Behaviors = Behaviors.ConvertAll(b => b.Clone());
            c.Tags = new List<string>(Tags);
            c.Scenes = new List<string>(Scenes);
            c.FunctionMap = FunctionMap.ConvertAll(f => f.Clone());
            c.Constraints = new InventionConstraints { MaxParts = Constraints.MaxParts, MaxSpeed = Constraints.MaxSpeed };
            c.Program = Program?.Clone();
            return c;
        }
    }

    public sealed class PartSpec
    {
        public string Id = "";
        public string Type = "";
        public Vector3 Position;
        public Vector3 Scale = Vector3.one;
        /// <summary>形（LabCatalog.Shapes）。空なら部品タイプの既定の形。</summary>
        public string Shape = "";
        /// <summary>素材（LabCatalog.Materials）。空なら部品タイプの既定の素材。</summary>
        public string Material = "";
        /// <summary>関節（任意。仕様 28.2）。</summary>
        public JointSpec Joint;
        /// <summary>この製品の中での役割（何のために付いているか）。説明の表示だけに使う（任意）。</summary>
        public string Role = "";
        /// <summary>品番（PartModels。任意）。あれば重さ・仕様・見た目をその品番にする（大きさの違いは体積の比で見積もる）。</summary>
        public string Model = "";
        /// <summary>品番の情報（無ければ null）。</summary>
        public PartModelInfo ModelInfo => PartModels.Find(Model);

        public PartSpec Clone()
        {
            var c = (PartSpec)MemberwiseClone();
            c.Joint = Joint?.Clone();
            return c;
        }
        public string ShapeOrDefault => !string.IsNullOrEmpty(Shape) ? Shape : LabCatalog.Part(Type)?.DefaultShape ?? "cylinder";
        public string MaterialOrDefault => !string.IsNullOrEmpty(Material) ? Material : LabCatalog.Part(Type)?.DefaultMaterial ?? "plastic";
    }

    /// <summary>機能対応表の1行。</summary>
    public sealed class FunctionNeed
    {
        public string Need = "";
        public List<string> Blocks = new List<string>();
        /// <summary>機能ではなく計測項目で確かめる要望（電池の持ち・部品代など）。実験カタログの計測項目のキー。</summary>
        public List<string> Metrics = new List<string>();
        /// <summary>simulated / simplified / unverifiable</summary>
        public string Status = "simulated";
        public string Note = "";
        /// <summary>しくみ（どの部品が何をしてこの要望をかなえるか）。説明の表示だけに使う（任意）。</summary>
        public string How = "";
        public FunctionNeed Clone() => new FunctionNeed { Need = Need, Blocks = new List<string>(Blocks), Metrics = new List<string>(Metrics), Status = Status, Note = Note, How = How };
    }

    public sealed class BehaviorSpec
    {
        public string Type = "";
        public string TargetPart;
        public Dictionary<string, float> Parameters = new Dictionary<string, float>();

        public BehaviorSpec Clone()
        {
            var c = (BehaviorSpec)MemberwiseClone();
            c.Parameters = new Dictionary<string, float>(Parameters);
            return c;
        }
    }

    public sealed class InventionConstraints
    {
        public const int HardMaxParts = 24;
        public int MaxParts = HardMaxParts;
        public float MaxSpeed = 3f;
    }

    public static class LabModes
    {
        public const string Dream = "dream";
        public const string Reality = "reality";
        public static bool IsValid(string m) => m == Dream || m == Reality;
        /// <summary>画面の名前。英語の名前だけでは意味が伝わらないので、何を考えるかを添える。</summary>
        public static string Label(string m) => m == Reality ? "現実の条件" : "空想の条件";
        public static string Caption(string m) => m == Reality ? "簡易モデルによる参考値" : "空想シミュレーション";
    }
}
