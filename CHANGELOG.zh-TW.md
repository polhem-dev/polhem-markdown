# 變更紀錄

[English](CHANGELOG.md) | **繁體中文**

Polhem.Markdown 各套件值得注意的變更，每個版本只列幾項重點。自 0.2.0 起，每個版本都連到
[`docs/zh-TW/changelogs/`](docs/zh-TW/changelogs/) 下的發佈說明，那裡完整描述每一項變更，並說明每項行為變更影響誰、
該怎麼處理。格式依循 [Keep a Changelog](https://keepachangelog.com/zh-TW/1.1.0/)，版號依循
[語意化版本](https://semver.org/lang/zh-TW/)。

## [Unreleased]

## [0.15.0] - 2026-12-16

詳細內容：[docs/zh-TW/changelogs/0.15.0.md](docs/zh-TW/changelogs/0.15.0.md)

- Avalonia 的 `MarkdownEditor` 可依文件結構擴大與縮小選取範圍：`ExpandSelection` 依序擴大到字、句子、整個段落（含每一行）、
  外層的各個區塊、各層章節與整份文件，`ShrinkSelection` 依原路退回。快捷鍵是 Shift+Alt+→ 與 ←，macOS 為 Ctrl+Shift+Cmd+→ 與 ←
  （polhem-dev/polhem-markdown#229）。

## [0.14.2] - 2026-12-16

詳細內容：[docs/zh-TW/changelogs/0.14.2.md](docs/zh-TW/changelogs/0.14.2.md)

- Avalonia `MarkdownReader` 的目錄改用彩色表情字型畫標題中的表情符號序列，和檢視器一致。之前在 Windows 上，1️⃣ 這類 keycap
  會畫成框框數字（polhem-dev/polhem-markdown#230）。

## [0.14.1] - 2026-12-15

詳細內容：[docs/zh-TW/changelogs/0.14.1.md](docs/zh-TW/changelogs/0.14.1.md)

- Avalonia 的 `MarkdownEditor` 會保留單獨按下 Cmd 或 Ctrl 之後送來的文字，例如 macOS 表情符號面板在 Ctrl+Cmd+Space 之後插入的
  表情符號。之前這筆文字會被當成快捷鍵打出的字而丟掉（polhem-dev/polhem-markdown#226）。

## [0.14.0] - 2026-12-15

詳細內容：[docs/zh-TW/changelogs/0.14.0.md](docs/zh-TW/changelogs/0.14.0.md)

- Avalonia 的 `MarkdownViewer` 可由應用程式設定排版：`BlockSpacing` 以字級的倍數設定區塊間距，`HeadingScale` 設定各級標題的大小，
  `ShowHeadingRules` 在一、二級標題下方畫線。預設值維持 0.13.1 的版面（polhem-dev/polhem-markdown#223）。

## [0.13.1] - 2026-12-15

詳細內容：[docs/zh-TW/changelogs/0.13.1.md](docs/zh-TW/changelogs/0.13.1.md)

- 在瀏覽器裡，Avalonia 的 `MarkdownViewer` 恢復顯示來自信任主機的 SVG 圖片，例如 `img.shields.io` 與 `sonarcloud.io`
  的徽章。之前在那裡都只顯示替代文字，因為檢視器在另開的執行緒上繪製 SVG，而沒有執行緒的 WebAssembly 無法啟動執行緒
  （polhem-dev/polhem-markdown#221）。

## [0.13.0] - 2026-12-14

詳細內容：[docs/zh-TW/changelogs/0.13.0.md](docs/zh-TW/changelogs/0.13.0.md)

- Avalonia 與 Blazor 的 `MarkdownReader.TextMaxWidth` 改指文字本身的寬度，不含閱讀區在左右各留的 16 像素，與
  `MarkdownEditor.TextMaxWidth` 對編輯器文字的意義相同。同樣的值，閱讀區的文字比以前寬 32 像素（polhem-dev/polhem-markdown#217）。
- 閱讀區文字周圍的空白可以設定：Avalonia 用 `MarkdownReader.TextPadding`，Blazor 用 `--pmd-reader-text-padding`。預設在文字上方留
  20 像素（原本 8 像素），第一行不再緊貼頂端。

## [0.12.2] - 2026-12-14

詳細內容：[docs/zh-TW/changelogs/0.12.2.md](docs/zh-TW/changelogs/0.12.2.md)

- 在 Mac 的瀏覽器裡，Avalonia 的 `MarkdownEditor` 依平台的按鍵設定，以 Cmd 全選、復原、複製、剪下與貼上。之前在那裡只有 Ctrl
  鍵有作用，因為 AvaloniaEdit 依作業系統決定它的按鍵（polhem-dev/polhem-markdown#214）。

## [0.12.1] - 2026-12-13

詳細內容：[docs/zh-TW/changelogs/0.12.1.md](docs/zh-TW/changelogs/0.12.1.md)

- 編輯器本身取得焦點後（例如應用切換到編輯時呼叫 `Focus()`），`MarkdownEditor` 的編輯鍵，例如 Backspace、Enter、方向鍵與
  Ctrl+Z，恢復正常。之前要先點一下文字這些鍵才有作用，在接了實體鍵盤的手機或平板上每次都會遇到（polhem-dev/polhem-markdown#211）。

## [0.12.0] - 2026-12-11

詳細內容：[docs/zh-TW/changelogs/0.12.0.md](docs/zh-TW/changelogs/0.12.0.md)

- Avalonia 與 Blazor 的 `MarkdownReader` 都新增 `CanPinOutline`，預設為 true。在沒有空間放內文旁欄位的地方（例如手機）設為 false，
  就會拿掉固定按鈕，目錄一律從細欄滑出，而 `OutlinePinned` 保留原值（polhem-dev/polhem-markdown#208）。

## [0.11.1] - 2026-12-10

詳細內容：[docs/zh-TW/changelogs/0.11.1.md](docs/zh-TW/changelogs/0.11.1.md)

- `MarkdownEditor` 支援 iOS 的輸入法。用注音或其他需要組字的輸入法在行尾打字不會再讓 app 閃退，組字中的文字會帶底線顯示在
  游標處，直到選字送出（polhem-dev/polhem-markdown#201）。
- `MarkdownEditor` 可在經過裁剪（trim）的應用中使用，例如 Avalonia.Browser 應用，不必自行加 `TrimmerRootAssembly`。
  套件現在會保留它載入的 AvaloniaEdit 已編譯樣板；先前裁剪後的應用啟動時會出現「No precompiled XAML found for
  avares://AvaloniaEdit/Themes/Base.xaml」錯誤（polhem-dev/polhem-markdown#200）。
- `Polhem.Markdown.Blazor` 需要 `Microsoft.AspNetCore.Components.Web` 10.0.16 以上，這是第一個修補 ASP.NET Core
  阻斷服務漏洞 GHSA-rqwp-67g9-2w53 的版本；原本接受 10.0.1。伺服器端應用改由 ASP.NET Core 共享框架提供這些元件，
  所以要更新到 10.0.16 的 runtime。

## [0.11.0] - 2026-12-05

詳細內容：[docs/zh-TW/changelogs/0.11.0.md](docs/zh-TW/changelogs/0.11.0.md)

- 可以顯示與讀取 front matter。`MarkdownOptions.ShowFrontMatter`（預設關閉）會讓兩個檢視器與 `MarkdownHtml` 顯示文字最上方的
  YAML 或 TOML 區塊：標題、含日期、作者與標籤的署名列，其餘欄位收在「More」切換鈕後面（`FrontMatterMoreLabel`）。
  `MarkdownFrontMatter.Read` 不必渲染就能讀取欄位，`ToPage` 也會以 `title` 欄位作為網頁標題。現在也認得 TOML front
  matter（`+++`）：預設隱藏（過去會顯示成段落），並在 `MarkdownEditor` 中以程式碼上色。新增 CSS 變數 `--pmd-tag-bg`（#195）。

## [0.10.0] - 2026-12-04

詳細內容：[docs/zh-TW/changelogs/0.10.0.md](docs/zh-TW/changelogs/0.10.0.md)

- `MarkdownHtml.ToPageAsync` 與 `ToFragmentAsync` 透過非同步函式讀取圖片（例如來自檔案或網路），一次讀幾張，讀完才輸出 HTML；
  宿主不必再先輸出一次 HTML 來收集圖片來源（#187）。
- Blazor 檢視器可以好好列印，瀏覽器的列印對話框也能存成 PDF：`polhem-markdown.css` 列印時不印程式碼與表格上的按鈕，
  程式碼與表格在紙寬內折行，避免在程式碼、圖表、數學式、表格列與圖片中間換頁；`MarkdownViewer.PrintAsync` 只列印檢視器，
  不印頁面的其他部分。`MarkdownHtml.ToPage` 輸出的 HTML 套用同一組列印規則（#189）。
- `Polhem.Markdown.Avalonia` 新增 `MarkdownPdf.WriteAsync`，把文字輸出成外觀與 Avalonia 檢視器相同、文字可搜尋的 PDF：
  程式碼與表格在紙寬內折行，換頁落在行、表格列與區塊之間，網址連結可以點，`#` 連結跳到標題所在頁。
  `MarkdownPdfOptions` 設定紙張（`MarkdownPdfPaper.A4`、`Letter`）、邊界、標題、作者、字型與圖片載入函式。
  套件改為參考 `Avalonia.Skia`（#188）。

## [0.9.1] - 2026-12-04

詳細內容：[docs/zh-TW/changelogs/0.9.1.md](docs/zh-TW/changelogs/0.9.1.md)

- Avalonia 檢視器與編輯器在粗體文字與標題中，以一般粗細繪製 `1️⃣`、`❤️` 這類表情符號序列。原本它們會被模擬加粗，
  而 Skia 的 PDF 後端畫不出模擬加粗的彩色表情符號，匯出的 PDF 裡就少了它們（#184）。

## [0.9.0] - 2026-12-02

詳細內容：[docs/zh-TW/changelogs/0.9.0.md](docs/zh-TW/changelogs/0.9.0.md)

- Blazor 檢視器可以依網址暫緩載入圖片，事後再載入，與 Avalonia 檢視器相同：`ImageRequestFilter` 逐一決定每個來源，
  `HeldBackImages` 與 `OnHeldBackImagesChanged` 告訴宿主哪些被擋下，`ReloadHeldBackImagesAsync` 載入它們，只重新呈現這些圖片所在的區塊（#170）。
- 從 Blazor 檢視器複製出的文字與 Avalonia 檢視器相同：圖片為替代文字、行內公式為 LaTeX（瀏覽器原本對圖片什麼都不複製、
  公式則是零散的符號），清單與表格的分隔方式也與 Avalonia 相同。`SelectAllAsync`、`CopyAsync` 與 `GetSelectedTextAsync`
  供宿主自己的編輯選單使用（#171）。
- Blazor 編輯器加入搜尋與取代，與 Avalonia 編輯器相同：Ctrl+F（⌘F）在文字上叫出搜尋列，Ctrl+H（⌥⌘F）多一列取代，
  可選擇大小寫相符、全字相符與正規表示式；宿主也能從程式碼搜尋、取代與開啟搜尋列（`FindAsync`、
  `ReplaceCurrentMatchAsync`、`ReplaceAllMatchesAsync`、`OpenFindAsync`、`OpenReplaceAsync`、`CloseFindAsync`）。
  設 `HandleFindShortcuts = false` 則把按鍵留給瀏覽器（#164）。
- Blazor 編輯器加入 `CutAsync`、`CopyAsync`、`PasteAsync` 與 `SelectAllAsync`，供宿主自己的編輯選單使用，另有
  `CaretOffset`。沒有選取文字時複製或剪下（包括按鍵）現在會取游標所在的整行，與 Avalonia 編輯器相同（#165）。
- Blazor 編輯器的工具列維持一列：放不下的按鈕收進列尾的選單，與 Avalonia 編輯器相同（`ToolbarMoreLabel`），不再換到第二列。
  `--pmd-popup-background` 設定選單與搜尋列的背景（#166）。
- Blazor 編輯器的範圍標示可以直接改變文字顏色（`MarkdownRangeMarkStyle.Foreground`），與 Avalonia 編輯器相同（#167）。
- Blazor 編輯器加入 `LineSpacing`、`TextMaxWidth` 與 `LineNumbersPadding`，與 Avalonia 編輯器相同：行高以字型本身行高的倍數設定、
  文字置中成一欄且行號在旁，以及行號與文字的間距。不設定時維持現有版面；主題也可用 `--pmd-editor-line-height`、
  `--pmd-editor-text-width` 與 `--pmd-line-number-gap` 設定（#168）。
- Blazor 編輯器可以用比例字型顯示文字，以 `--pmd-editor-font` 設定：編輯器偵測到比例字型時，粗體改以較粗的描邊繪製、斜體改為正體，
  讓顏色與底下輸入的文字保持對齊。textarea 只能用一種字型，所以程式碼也使用同一字型；行號維持等寬數字，
  `--pmd-line-number-font` 設定行號的字型（#169）。
- Mermaid 圖改由 [Mermaider](https://github.com/nullean/mermaider) 繪製，這是 `Polhem.Markdown` 新增的相依套件：
  它能讀的類型（類別圖、狀態圖、ER 圖、甘特圖、圓餅圖、心智圖等）都會畫出，不再只有流程圖與循序圖；含它不支援的敘述
  （例如 `click`）時，兩個檢視器都以程式碼顯示。圖表使用檢視器的文字與連結顏色；Blazor 可用 `--pmd-diagram-bg`
  設定圖表底色，方塊也不再有陰影（#179）。

## [0.8.0] - 2026-12-02

詳細內容：[docs/zh-TW/changelogs/0.8.0.md](docs/zh-TW/changelogs/0.8.0.md)

- 比檢視器寬的表格會在可見部分的右上角顯示按鈕，按下後把整個表格蓋在視窗或頁面上，可上下左右捲動（`ExpandTables`，預設開啟；
  `ExpandTableLabel` 可翻譯按鈕文字）。Blazor 檢視器的表格儲存格改為不換行，與 Avalonia 檢視器一致，寬表格會橫向捲動，
  不再把字詞拆開（#157）。
- 在兩個編輯器中選取文字後輸入 Markdown 記號（`*`、`_`、`` ` ``、`~`、`[` 或 `(`），會以該記號包住選取範圍並保持選取，
  連按兩次 `*` 即成粗體。沒有選取時，以及輸入法組字送出的文字，輸入行為不變（#155）。
- 在兩個編輯器中，於單行的選取文字上貼上網址（`http`、`https` 或 `mailto`），會讓選取文字成為指向該網址的連結
  `[選取文字](網址)`，一次復原即可還原；其他文字照常貼上（#154）。
- 在表格中，兩個編輯器的 Tab 與 Shift+Tab 會移到下一個或上一個儲存格並對齊整個表格，寬字元算兩欄；在最後一格按 Tab
  會新增一列。`FormatTable`（Blazor 為 `FormatTableAsync`）讓宿主從自己的指令對齊游標所在的表格（#156）。

## [0.7.3] - 2026-11-30

詳細內容：[docs/zh-TW/changelogs/0.7.3.md](docs/zh-TW/changelogs/0.7.3.md)

- Avalonia 檢視器不再讀取路徑開頭斜線經過跳脫（`file:///%5Chost/share/a.png`）、在 Windows 上會指向網路分享的 `file` 圖片；
  改依解析後的路徑判斷，在查看檔案之前就決定。宿主未處理連結時，檢視器也不再自行開啟指向分享的 `file` 連結（#147）。
- Avalonia 檢視器的 block 數學式在主題或檢視器前景色改變時，會以新的文字顏色重繪，不再維持舊顏色（#148）。
- 未勾選的工作清單方框改以淡化的文字顏色繪製，不再使用分隔線顏色，在淺色與深色主題下與背景的對比都至少 3:1；兩個檢視器皆同（#149）。

## [0.7.2] - 2026-11-30

詳細內容：[docs/zh-TW/changelogs/0.7.2.md](docs/zh-TW/changelogs/0.7.2.md)

- 閱讀器目錄的 pin 按鈕在固定時只顯示圖示，後面不再有實心方框；Avalonia 與 Blazor 閱讀器皆同。

## [0.7.1] - 2026-11-30

詳細內容：[docs/zh-TW/changelogs/0.7.1.md](docs/zh-TW/changelogs/0.7.1.md)

- Avalonia 檢視器預設會畫出 SonarCloud 徽章（`sonarcloud.io`）：該主機已列入 `TrustedSvgHosts` 的預設名單。

## [0.7.0] - 2026-11-30

詳細內容：[docs/zh-TW/changelogs/0.7.0.md](docs/zh-TW/changelogs/0.7.0.md)

- Avalonia 檢視器可以依網址暫緩載入圖片，事後再載入，就像郵件程式：`ImageRequestFilter` 逐一決定每個來源與重新導向，
  `HeldBackImages` 與 `HeldBackImagesChanged` 告訴宿主哪些被擋下，`ReloadHeldBackImages` 載入它們，已顯示的圖片不會重新下載。

## [0.6.1] - 2026-11-30

詳細內容：[docs/zh-TW/changelogs/0.6.1.md](docs/zh-TW/changelogs/0.6.1.md)

- `MarkdownOptions.AllowedImageHosts` 讓圖片只從列出的主機載入，兩個檢視器與 `MarkdownHtml` 都適用；Avalonia 檢視器的載入器只跟隨到允許網址的重新導向。
- Avalonia 檢視器的 `SelectAll`、`SelectedText` 與 `CopyAsync` 改為公開，供宿主的編輯選單使用。

## [0.6.0] - 2026-11-30

詳細內容：[docs/zh-TW/changelogs/0.6.0.md](docs/zh-TW/changelogs/0.6.0.md)

- Blazor 的 `MarkdownEditor` 可以讀取與設定選取範圍、以一個復原步驟取代範圍、標示範圍、告知範圍在畫面上的位置，並能先預覽再決定取代
  （`PreviewReplaceAsync`）。
- Avalonia 編輯器可以先預覽再決定取代（`PreviewReplace`），範圍標示也能改變文字顏色（`MarkdownRangeMarkStyle.Foreground`）。
- Avalonia 編輯器可以設定行距、置中的文字欄與程式碼字型（`LineSpacing`、`TextMaxWidth`、`MonospaceFontFamily`），行號保持等寬字型並與文字留出間隔。
- Avalonia 編輯器的工具列保持單行，放不下的按鈕收進選單。
- Avalonia 編輯器新增 `Cut`、`Copy`、`PasteAsync` 與 `SelectAll`，在 macOS 上以 Cmd+Shift+Z 重做，可用按鍵跳到文件頭尾，
  按住 Cmd 或 Ctrl 而沒有指令處理的按鍵不再輸入字元。
- Avalonia 的編輯器與檢視器以 emoji 字型完整繪製 `1️⃣` 這類 emoji 序列。

## [0.5.0] - 2026-11-28

詳細內容：[docs/zh-TW/changelogs/0.5.0.md](docs/zh-TW/changelogs/0.5.0.md)

- Avalonia 的 `MarkdownEditor` 可以讀取與設定選取範圍，並以一個復原步驟取代一個或多個範圍（`Replace`、`MarkdownReplacement`）。
- Avalonia 編輯器可以畫出宿主在原文範圍上加的標示（`AddMark`），並告知範圍在畫面上的位置（`GetTextBounds`、`ViewChanged`）。
- Avalonia 編輯器可以在原文中搜尋與取代，可選擇大小寫相符、全字相符與正規表示式。Ctrl+F（⌘F）改為打開這個搜尋列，
  不再是 AvaloniaEdit 的搜尋面板。Blazor 編輯器尚未提供這些功能。
- 兩個檢視器都可以在程式碼區塊加上宿主自己的按鈕（`CodeBlockActions`）。
- `MarkdownHtml` 依檢視器的安全政策把文字輸出成獨立 HTML 網頁或片段，樣式使用相同的 `--pmd-*` 變數。

## [0.4.1] - 2026-11-27

詳細內容：[docs/zh-TW/changelogs/0.4.1.md](docs/zh-TW/changelogs/0.4.1.md)

- `IsStreaming` 會補完寫在同一行的顯示數學（`$$x = 1$$`）之後的文字。0.4.0 把這一行當成一個沒有結束的數學區塊開頭，使得之後的
  連結、圖片、強調與表格標題列在回覆送達時露出原始 Markdown。

## [0.4.0] - 2026-11-26

詳細內容：[docs/zh-TW/changelogs/0.4.0.md](docs/zh-TW/changelogs/0.4.0.md)

- 兩個套件新增 `MarkdownReader`：把 viewer 排在置中的欄位中捲動，邊緣附目錄，可浮在文字上或釘選在旁邊。兩個檢視器都會列出
  文字中的標題（`Headings`），並能捲動到指定標題（`ScrollToHeading`、`ScrollToHeadingAsync`）。
- 文件內搜尋：Avalonia 有搜尋列（Ctrl+F、⌘F），兩個檢視器有相同的搜尋 API。
- 圖片可用原尺寸開啟、縮放與平移（`ZoomImages`），並有儲存原始檔的按鈕。
- 兩個檢視器會把仍在送達的回覆依完成後的樣子呈現（`IsStreaming`），Blazor 檢視器只重新渲染變更影響到的區塊。
- Avalonia 檢視器可跨區塊選取與複製文字，並告訴螢幕閱讀器文字各部分是什麼。沒有連結的段落不再是 Tab 停駐點。

## [0.3.1] - 2026-11-25

詳細內容：[docs/zh-TW/changelogs/0.3.1.md](docs/zh-TW/changelogs/0.3.1.md)

- `Polhem.Markdown.Blazor` 標記為支援裁剪與 AOT，並在 Blazor WebAssembly 應用程式中以裁剪方式驗證。只裁剪標記為可裁剪組件的
  應用程式（`TrimMode=partial`）現在也會裁剪這個組件。

## [0.3.0] - 2026-11-25

詳細內容：[docs/zh-TW/changelogs/0.3.0.md](docs/zh-TW/changelogs/0.3.0.md)

- `Polhem.Markdown.Blazor` 新增 `MarkdownEditor`，在原生 textarea 中編輯 Markdown 原始碼，依檢視器讀取文字的方式上色，
  有格式指令、清單按鍵與自己的復原紀錄，並可與檢視器同步。
- 兩個編輯器都顯示工具列（`ShowToolbar`，預設開啟；`ToolbarLabels` 替換英文標籤），Blazor 編輯器也有了與 Avalonia 版相同的
  行號（`ShowLineNumbers`）。
- `MarkdownFormat` 新增 `Image`、`Table` 與 `HorizontalRule`；編輯器新增標題循環（`CycleHeading`）。
- Blazor 的 `MarkdownViewer` 能在原始碼位置與捲動位置之間換算，並把按住命令鍵的點選回報為要求跳到原始碼。
- 升級的應用會在 Avalonia 編輯器中看到多出的工具列，Tab 也不再停在編輯器本身。

## [0.2.1] - 2026-11-24

詳細內容：[docs/zh-TW/changelogs/0.2.1.md](docs/zh-TW/changelogs/0.2.1.md)

- `Polhem.Markdown.Avalonia` 不再匯出 0.2.0 起多出的 `CompiledAvaloniaXaml.!XamlLoader` 與
  `CompiledAvaloniaXaml.!AvaloniaResources` 型別。

## [0.2.0] - 2026-11-24

詳細內容：[docs/zh-TW/changelogs/0.2.0.md](docs/zh-TW/changelogs/0.2.0.md)

- 兩個檢視器支援 Mermaid 圖、程式碼上色、圖片、數學公式、註腳、GitHub 警示、刪除線、任務清單、emoji 短碼與標題錨點，
  README 風格的 raw HTML 經白名單轉成節點。
- 相對連結與圖片依 `MarkdownOptions.BaseUri` 解析。
- `Polhem.Markdown.Avalonia` 新增 Markdown 原始碼編輯器 `MarkdownEditor`，附格式指令（`Polhem.Markdown.MarkdownFormat`），
  檢視器可與它同步捲動。
- `MarkdownViewer.CjkFontFamily` 讓 Avalonia 檢視器的粗體中日韓文字維持粗體。
- `Polhem.Markdown.Avalonia` 新增相依 `Svg.Skia` 與 `Avalonia.AvaloniaEdit`。
- 圖片預設會載入，白名單內的 raw HTML 改為呈現，不再以文字顯示。
- 大量巢狀的行內語法不再造成堆疊溢位、使應用程式崩潰。

## [0.1.0] - 2026-11-21

### 新增

- `Polhem.Markdown` 以 Markdig 解析 Markdown，轉成檢視器呈現的模型：標題、段落、強調、行內程式碼、連結、清單、
  程式碼區塊、引用、表格與分隔線。raw HTML 以文字顯示，圖片顯示其替代文字，只有 scheme 在允許清單內的連結可以點選
  （`MarkdownOptions.AllowedLinkSchemes`，預設為 `http`、`https`、`mailto`）。
- `Polhem.Markdown.Avalonia` 新增 `MarkdownViewer` 控制項，顯示 Markdown 文字：文字可選取、連結可點選（會向上傳遞的
  `LinkActivated` 事件）、程式碼區塊附複製鈕，並支援表格。內容變更時只重建原文有變動的區塊。
- `Polhem.Markdown.Blazor` 新增 `MarkdownViewer` 元件，把 Markdown 文字呈現為語意化 HTML：連結以 `OnLinkActivated`
  交給宿主、程式碼區塊附複製鈕，樣式以 `--pmd-*` CSS 變數設定。

[Unreleased]: https://github.com/polhem-dev/polhem-markdown/compare/v0.14.0...HEAD
[0.14.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.13.1...v0.14.0
[0.13.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.13.0...v0.13.1
[0.13.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.12.2...v0.13.0
[0.12.2]: https://github.com/polhem-dev/polhem-markdown/compare/v0.12.1...v0.12.2
[0.12.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.12.0...v0.12.1
[0.12.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.11.1...v0.12.0
[0.11.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.11.0...v0.11.1
[0.11.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.10.0...v0.11.0
[0.10.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.9.1...v0.10.0
[0.9.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.9.0...v0.9.1
[0.9.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.8.0...v0.9.0
[0.8.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.7.3...v0.8.0
[0.7.3]: https://github.com/polhem-dev/polhem-markdown/compare/v0.7.2...v0.7.3
[0.7.2]: https://github.com/polhem-dev/polhem-markdown/compare/v0.7.1...v0.7.2
[0.7.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.7.0...v0.7.1
[0.7.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.6.1...v0.7.0
[0.6.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.6.0...v0.6.1
[0.6.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.4.1...v0.5.0
[0.4.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.3.1...v0.4.0
[0.3.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.3.0...v0.3.1
[0.3.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.2.1...v0.3.0
[0.2.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/polhem-dev/polhem-markdown/releases/tag/v0.1.0
