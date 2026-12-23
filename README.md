# もるちゃんのおさんぽ · MoruWalk

![歩くもるちゃん](Moru.gif)

画面のふちを時計回りに、ひたすらおさんぽ。四隅はカーブに沿ってくるりと回ります。つまんで投げると何度か弾んで、何事もなかったように歩き出します。

## ダウンロード · v0.4

| OS | ダウンロード | 使い方 |
| --- | --- | --- |
| Windows | [MoruWalk-Lite.exe](https://github.com/sourcekatsudon/MoruWalk/releases/download/v0.4/MoruWalk-Lite.exe) | 保存したい場所に置いて起動。Windows Forms と .NET Framework を使用します。 |
| macOS 11以降（Apple Silicon・Intel） | [MoruWalk-Lite.dmg](https://github.com/sourcekatsudon/MoruWalk/releases/download/v0.4/MoruWalk-Lite.dmg) | ディスクイメージを開き、MoruWalk.app を「アプリケーション」にコピーして起動します。 |

試作版です。Windows 版は未署名、Mac 版はアドホック署名のみで Apple の公証は受けていません。OS によっては起動を制限されます。歩行とバウンドの計算をテストしています。両 OS の実機での GUI・自動起動は未検証です。[SHA-256 チェックサム](SHA256SUMS.txt)

## v0.4 の変更点

- Windows・Mac ともに GIF の加工済みフレームを再利用し、描画更新を毎秒約25回に抑えました。時計の文字は分が変わったときに描き直します。
- 設定画面の右上に、アプリ自身の CPU 使用率を直近約60秒の平均で表示します。1コアのフル稼働を100%とし、OS側のウィンドウ描画プロセスは含みません。実機での削減率は未確認です。
- 旧版から更新する場合は、旧版を終了してから入れ替えてください。Windows でログイン時の起動を設定済みの場合は、旧版で解除してから新版で登録し直してください。

## 遊び方

- **つまむ**　ドラッグして離すと落下します。横に振って離すと、その勢いで飛びます。
- **時計をつける**　お尻から糸で引っ張る付箋に、今の時刻を表示します。
- **好みに合わせる**　歩く速さ、表示サイズ、モザイクの強さを調整できます。
- **別の GIF で歩く**　「GIFを開く」で選び、左のプレビューをドラッグして切り抜きます。左向きでその場歩きする透過 GIF がおすすめです。右向きの画像は左右反転できます。
- **歩く範囲を変える**　モニターを選び、左・上・幅・高さを画面に対する割合で指定して「範囲を適用」を押します。

初回起動時に設定画面が開きます。閉じてもおさんぽは続きます。もるちゃんの右クリック、Windows の通知領域、Mac のメニューバーから設定と終了を選べます。

ログイン時の自動起動は初期設定でオフです。オンにした場合は移動・削除の前に設定で解除してください。Windows は現在のユーザーの Run キー、Mac はユーザーの LaunchAgents に登録します。

## ソースからビルド

リポジトリ直下で実行します。

### Windows

Windows で .NET Framework 4.8 Developer Pack を用意し、Visual Studio の開発者コマンドプロンプトで実行します。Mono の実行用ライブラリでビルドすると、Windows では Queue<T> の参照先が合わずに起動に失敗します。

```bat
set "FX=%ProgramFiles(x86)%\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
csc /noconfig /nostdlib+ /target:winexe /optimize+ /codepage:65001 /r:"%FX%\mscorlib.dll" /r:"%FX%\System.dll" /r:"%FX%\System.Windows.Forms.dll" /r:"%FX%\System.Drawing.dll" /resource:Moru.gif,Moru.gif /win32icon:icon.ico /out:MoruWalk-Lite.exe Moru.cs
```

### macOS

Xcode Command Line Tools を使って手元の Mac 用にビルドできます。

```sh
mkdir -p MoruWalk.app/Contents/MacOS MoruWalk.app/Contents/Resources
cp Info.plist MoruWalk.app/Contents/
cp Moru.gif Moru.icns MoruWalk.app/Contents/Resources/
xcrun clang -O2 -fobjc-arc -fblocks -framework QuartzCore -framework Cocoa -framework CoreGraphics Moru.m -o MoruWalk.app/Contents/MacOS/MoruWalk
codesign --force --sign - MoruWalk.app
```
