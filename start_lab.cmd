@echo off
rem IMPOSSIBLE LAB：PC 側の準備をまとめて起動する（AI プロキシ・音声入力の Whisper・Quest への USB 中継）
rem 止めるときはこの窓で Ctrl+C を押す
cd /d "%~dp0proxy"
rem 送ったメールの画面（/mail）を出す。メールを外へ送らないこの PC のデモ用。外から使えるサーバーでは付けない
set ILAB_DEV_MAIL=on
npm start
