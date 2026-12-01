// 15 技術スタックのロゴ（media/stack/ の白一色の SVG を文字として読み込む。build.mjs で .svg は text）。
// 出どころ：Simple Icons（多くのロゴ）、devicon（C#）、Khronos（OpenXR）、NUnit の GitHub（NUnit）、Poly Haven のロゴキット（Poly Haven）。
// 形だけを取り出して白一色に直したもの。色を付け直さない（各社のロゴの決まり）。
import android from "../media/stack/android.svg";
import anthropic from "../media/stack/anthropic.svg";
import blender from "../media/stack/blender.svg";
import chrome from "../media/stack/chrome.svg";
import claude from "../media/stack/claude.svg";
import csharp from "../media/stack/csharp.svg";
import css from "../media/stack/css.svg";
import esbuild from "../media/stack/esbuild.svg";
import ffmpeg from "../media/stack/ffmpeg.svg";
import github from "../media/stack/github.svg";
import html from "../media/stack/html.svg";
import javascript from "../media/stack/javascript.svg";
import meta from "../media/stack/meta.svg";
import nodejs from "../media/stack/nodejs.svg";
import nunit from "../media/stack/nunit.svg";
import openxr from "../media/stack/openxr.svg";
import polyhaven from "../media/stack/polyhaven.svg";
import python from "../media/stack/python.svg";
import threejs from "../media/stack/threejs.svg";
import typescript from "../media/stack/typescript.svg";
import unity from "../media/stack/unity.svg";
import zod from "../media/stack/zod.svg";

export const STACK_ICONS = {
  android, anthropic, blender, chrome, claude, csharp, css, esbuild, ffmpeg, github, html, javascript,
  meta, nodejs, nunit, openxr, polyhaven, python, threejs, typescript, unity, zod,
};
