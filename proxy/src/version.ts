// アプリとサーバーの通信の取り決めの版（2026-12-09、SERVICE_READINESS 17）。
// アプリは要求に x-ilab-protocol（取り決めの版。C# の ProxyProtocol.Version）と x-ilab-app（アプリの版）を付ける。
// 要求や応答の形・発明 DNA の版（schemaVersion）を、古いアプリが読めない形に変えたら PROTOCOL_VERSION を上げ、
// 古いアプリを断るときは MIN_APP_PROTOCOL も上げる。版を付けていない今までのアプリは 0 とみなす。
import type { IncomingMessage } from "node:http";
import { HttpError } from "./http-util.ts";

/** このサーバーが話す取り決めの版。 */
export const PROTOCOL_VERSION = 1;
/** これより古いアプリは断り、更新を促す（0 なら版を付けていないアプリも受け付ける）。 */
export const MIN_APP_PROTOCOL = 0;

export const PROTOCOL_HEADER = "x-ilab-protocol";
export const APP_HEADER = "x-ilab-app";

/** 要求がアプリから来たものか（AI 設計・音声の入口か、発案者の鍵が付いている）。ブラウザーのサイトは版を見ない。 */
function fromApp(req: IncomingMessage, pathname: string): boolean {
  return pathname.startsWith("/v1/") || req.headers[PROTOCOL_HEADER] !== undefined || req.headers["x-ilab-creator"] !== undefined;
}

/** アプリが送った取り決めの版。付いていなければ 0、アプリ以外なら null。 */
export function appProtocol(req: IncomingMessage, pathname: string): number | null {
  if (!fromApp(req, pathname)) return null;
  const raw = req.headers[PROTOCOL_HEADER];
  if (raw === undefined) return 0;
  const v = Number(Array.isArray(raw) ? raw[0] : raw);
  return Number.isInteger(v) && v >= 0 ? v : -1;
}

/**
 * アプリの版を確かめる。古すぎれば 426（app_outdated。アプリを更新してもらう）、
 * サーバーより新しければ 409（server_outdated。サーバーの更新を待ってもらう）。版の書き方がおかしければ 400。
 */
export function checkAppProtocol(req: IncomingMessage, pathname: string, min = MIN_APP_PROTOCOL, current = PROTOCOL_VERSION): void {
  const v = appProtocol(req, pathname);
  if (v === null) return;
  if (v < 0) throw new HttpError(400, "bad_protocol", "アプリの版を読めません");
  if (v < min) throw new HttpError(426, "app_outdated", "アプリの版が古いため使えません。アプリを最新の版に更新してください");
  if (v > current) throw new HttpError(409, "server_outdated", "サーバーがアプリより古い版です。しばらくしてから試してください");
}
