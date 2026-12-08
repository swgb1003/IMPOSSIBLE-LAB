// Unity の LabCatalog から書き出した catalog.json を読む（部品・機能・パラメータ範囲・実験カタログの唯一の出典は C# 側）。
import { readFileSync } from "node:fs";

export interface PartTypeInfo {
  type: string; labelJa: string; minScale: number; maxScale: number;
  /** まとまり（partGroups）と既定の形・素材。古い catalog.json には無い。 */
  group?: string; defaultShape?: string; defaultMaterial?: string;
}
/** 部品の品番（同じ種類の中の仕様違い。値は汎用部品の目安）。 */
export interface PartModelInfo {
  id: string; type: string; labelJa: string; shape: string; size: number[]; massKg: number; priceJpy: number; ip: number;
  tags: string[]; specs: Record<string, number>;
}
export interface ParameterInfo { key: string; labelJa: string; unit: string; min: number; max: number; default: number }
export interface BehaviorInfo {
  type: string; labelJa: string; requiresTargetPart: boolean; allowedTargetTypes: string[]; parameters: ParameterInfo[];
  /** 簡易モデルの説明（5週目〜）。 */
  modelJa?: string;
}
export interface CategoryInfo { id: string; labelJa: string; experimentAvailable: boolean }
export interface NamedOption { id: string; labelJa: string }
export interface MaterialInfo { id: string; labelJa: string; densityKgM3: number; priceJpyPerKg?: number }
export type AppearanceInfo = NamedOption;
export interface ScenarioInfo { id: string; labelJa: string; description: string; allowedModules: string[] }
export interface ModuleInfo { id: string; labelJa: string; params: ParameterInfo[] }
export interface MetricInfo {
  key: string; labelJa: string; unit: string; lowerIsBetter: boolean; realityOnly: boolean;
  scenarios: string[]; anyBlocks: string[]; modules: string[]; min: number; max: number;
  /** 発明にあれば値に効く機能（必須ではない。例：取り付けの余裕はくっつく機能の力を使う。古い catalog.json には無い。2026-12-07）。 */
  usesBlocks?: string[];
  /** stand で測るときだけ追加で必要なモジュール（古い catalog.json には無い）。 */
  standModules?: string[];
  /** 電気を使う部品か機能が必要（1日使う。古い catalog.json には無い）。 */
  needsPower?: boolean;
  /** アプリの既定の目安（実験計画の基準に使う。古い catalog.json には無い）。 */
  defaultCriterion?: { op: string; value: number } | null;
  /** 安全と体の負担の計測か（古い catalog.json には無い）。 */
  bodyOrSafety?: boolean;
  /** 規格で確かめた上限（appliesTo "" はすべて、"helmet" はヘルメット。古い catalog.json には無い）。 */
  verifiedLimit?: { op: string; value: number; appliesTo: string; sourceJa: string } | null;
  /** 確かめる実験の計測に要る発明の形（worn・head・electric など。古い catalog.json には無い）。 */
  needs?: string;
}
/** 動作プログラム（仕様 28章）のセンサー・動作・上限。 */
export interface SensorInfo { id: string; labelJa: string; unit: string; min: number; max: number; isBool: boolean; requires: string }
export interface ProgramCatalog {
  sensors: SensorInfo[];
  actions: string[];
  ops: string[];
  limits: {
    maxRules: number; maxActionsPerRule: number; maxFlags: number; maxConditions: number; maxLabelLength: number;
    maxJoints: number; maxJointDepth: number; maxCooldown: number; minWait: number; maxWait: number;
    hingeLimit: number; hingeSpeedMin: number; hingeSpeedMax: number; sliderLimit: number; sliderSpeedMin: number; sliderSpeedMax: number;
  };
}
export interface Catalog {
  schemaVersion?: number;
  partTypes: PartTypeInfo[];
  behaviors: BehaviorInfo[];
  categories: CategoryInfo[];
  /** 外観プリセット（色の組み合わせ）。古い catalog.json には無い。 */
  appearances?: AppearanceInfo[];
  tags: NamedOption[];
  /** 使う場面のタグ。古い catalog.json には無い。 */
  scenes?: NamedOption[];
  mounts: NamedOption[];
  shapes: NamedOption[];
  /** 部品のまとまり・品番。古い catalog.json には無い。 */
  partGroups?: NamedOption[];
  partModels?: PartModelInfo[];
  materials: MaterialInfo[];
  functionStatuses: string[];
  experiments: { scenarios: ScenarioInfo[]; modules: ModuleInfo[]; metrics: MetricInfo[] };
  program: ProgramCatalog;
  limits: {
    maxParts: number; maxBehaviors: number; positionLimitXZ: number; positionMinY: number; positionMaxY: number;
    maxNameLength: number; maxPurposeLength: number; maxRequestLength: number;
    maxTags: number; maxFunctionNeeds: number; maxNeedLength: number; maxNoteLength: number;
    /** 説明の文（製品の概要・部品の役割・しくみ）。古い catalog.json には無いので既定値で補う。 */
    maxOverviewLength: number; maxRoleLength: number; maxHowLength: number;
    /** 使う人の文の長さ・場面のタグの数。古い catalog.json には無い。 */
    maxUsersLength?: number; maxScenes?: number;
    maxPlans: number; maxModules: number; maxMetrics: number; maxCriteria: number; maxReasonLength: number;
    minDurationSec: number; maxDurationSec: number;
  };
}

export function loadCatalog(path: string): Catalog {
  const c = JSON.parse(readFileSync(path, "utf8")) as Catalog;
  if (!Array.isArray(c.partTypes) || c.partTypes.length === 0) throw new Error("catalog.json: partTypes がありません");
  if (!Array.isArray(c.behaviors) || c.behaviors.length === 0) throw new Error("catalog.json: behaviors がありません");
  if (!c.limits || typeof c.limits.maxParts !== "number") throw new Error("catalog.json: limits がありません");
  for (const k of ["tags", "mounts", "shapes", "materials", "functionStatuses"] as const)
    if (!Array.isArray(c[k]) || c[k].length === 0) throw new Error(`catalog.json: ${k} がありません（Unity で ExportProxyCatalog を実行してください）`);
  if (!c.experiments || !Array.isArray(c.experiments.scenarios) || !Array.isArray(c.experiments.metrics))
    throw new Error("catalog.json: experiments がありません（Unity で ExportProxyCatalog を実行してください）");
  if (!c.program || !Array.isArray(c.program.sensors) || c.program.sensors.length === 0)
    throw new Error("catalog.json: program がありません（Unity で ExportProxyCatalog を実行してください）");
  return c;
}

/** 今の画面で実験場を選ぶのに使う、従来のタグ（カテゴリ）。 */
export function legacyCategories(c: Catalog): CategoryInfo[] {
  return c.categories.filter((x) => x.experimentAvailable);
}
