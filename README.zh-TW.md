# Polhem.Markdown

[English](README.md) | **繁體中文**

[![Build CI](https://github.com/polhem-dev/polhem-markdown/actions/workflows/build-ci.yml/badge.svg)](https://github.com/polhem-dev/polhem-markdown/actions/workflows/build-ci.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-markdown&metric=alert_status)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-markdown)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-markdown&metric=bugs)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-markdown)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-markdown&metric=vulnerabilities)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-markdown)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-markdown&metric=code_smells)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-markdown)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-markdown&metric=coverage)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-markdown)

.NET 的 Markdown 檢視器，讓同一段文字在不同前端呈現一致，另有 Avalonia 與 Blazor 的 Markdown 原始碼編輯器。一個套件負責解析並套用安全政策，
各 UI 框架的套件負責呈現結果、在外層提供附目錄的閱讀區，以及編輯原始碼。

| 套件 | 用途 |
|------|------|
| [Polhem.Markdown](https://www.nuget.org/packages/Polhem.Markdown) | 解析（使用 [Markdig](https://github.com/xoofx/markdig)）、各檢視器共用的安全政策，以及 HTML 匯出 |
| [Polhem.Markdown.Avalonia](https://www.nuget.org/packages/Polhem.Markdown.Avalonia) | Avalonia 的檢視器控制項、附目錄的閱讀區控制項，以及原始碼編輯器控制項 |
| [Polhem.Markdown.Blazor](https://www.nuget.org/packages/Polhem.Markdown.Blazor) | Blazor 的檢視器元件，輸出以 CSS 變數設定樣式的語意化 HTML，另有附目錄的閱讀區元件與原始碼編輯器元件 |

各版變更見 [CHANGELOG](CHANGELOG.zh-TW.md)。
套件目前是 0.x：minor 版仍可能變更 API，CHANGELOG 會寫明。

## 檢視器支援的功能

![同一段回覆在 Blazor 與 Avalonia 檢視器中的呈現](docs/images/viewer-hero.png)

兩個檢視器呈現的是同一個模型，所以同一段回覆在瀏覽器、桌面或行動 App 中看起來一致。上圖是範例文字開頭在兩邊的樣子。

### 一覽

| 語法或功能 | 寫法或效果 | Avalonia | Blazor |
|------------|------------|:--------:|:------:|
| 標題、強調、引言、清單、分隔線 | CommonMark | ✓ | ✓ |
| 刪除線 | `~~text~~` | ✓ | ✓ |
| 待辦清單 | `- [x] done` | ✓ | ✓ |
| 可設定欄位對齊的表格 | `:--`、`:-:`、`--:` | ✓ | ✓ |
| 註腳 | `text[^note]` | ✓ | ✓ |
| GitHub 警示區塊 | `> [!NOTE]`、`[!TIP]`、`[!IMPORTANT]`、`[!WARNING]`、`[!CAUTION]` | ✓ | ✓ |
| emoji 短碼 | `:wave:` | ✓ | ✓ |
| Front matter | YAML（`---`）與 TOML（`+++`）：隱藏，或顯示成標題、署名列與標籤，其餘欄位收在 More 裡（`ShowFrontMatter`）；`MarkdownFrontMatter.Read` 讀取欄位 | ✓ | ✓ |
| 連到標題的連結 | `[setup](#setup)` 會捲動到該標題 | ✓ | ✓ |
| 程式碼區塊 | 顯示語言、複製按鈕，常見語言有語法上色 | ✓ | ✓ |
| 程式碼區塊動作 | 宿主自己的按鈕放在 Copy 旁，例如「插入到游標處」，可指定出現在哪些區塊（`CodeBlockActions`） | ✓ | ✓ |
| Mermaid 圖表 | 流程圖、循序圖、類別圖、狀態圖、ER 圖、甘特圖、圓餅圖，以及 Mermaider 能畫的其他類型，不執行腳本 | ✓ | ✓ |
| 數學公式 | `$…$`、`$$…$$` 與 ` ```math `，不執行腳本 | ✓ | ✓ |
| README 常用的 HTML | `<div align>`、`<details>`、`<sup>`、`<kbd>`、`<img>`、`<picture>`；其他 HTML 會捨棄 | ✓ | ✓ |
| 連結 scheme | 只有允許的 scheme 可以點擊（預設 `http`、`https`、`mailto`） | ✓ | ✓ |
| 圖片 scheme | 只有允許的 scheme 會載入（預設 `https`） | ✓ | ✓ |
| 圖片主機 | 宿主列出主機時，只有列出的主機會載入（`AllowedImageHosts`） | ✓ | ✓ |
| 暫緩載入圖片 | 宿主逐一網址決定是否載入、得知哪些圖片被擋下，並在事後載入，就像郵件程式（`ImageRequestFilter`） | ✓ | ✓ |
| SVG 圖片 | | 限信任的徽章主機 | 所有允許的圖片 |
| 選取文字 | 拖曳可跨越多個區塊；兩邊複製出相同的純文字：表格儲存格之間以 Tab 分隔，圖片為替代文字，公式為 LaTeX；宿主的編輯選單可全選與複製 | ✓ | ✓ |
| 串流 | 回覆陸續送達時反覆設定文字；開啟 `IsStreaming` 時，回覆尚未結束的語法會先依完成後的樣子呈現 | ✓ | ✓ |
| 亮色與暗色主題 | | Brush 屬性 | CSS 變數 |
| 原文位置 | 讓編輯器與檢視器同步 | ✓ | ✓ |
| 標題 | 列出標題供目錄使用，並可依 id 捲動到該標題 | ✓ | ✓ |
| 目錄 | `MarkdownReader` 捲動 viewer，邊緣的細欄畫出標題；清單可浮在文字上或釘選在旁邊，並標示正在閱讀的章節 | ✓ | ✓ |
| 文件內搜尋 | Avalonia 按 Ctrl+F（⌘F）叫出搜尋列，Blazor 用瀏覽器原生搜尋；兩邊有相同的 API | ✓ | ✓ |
| 寬表格 | 比檢視器寬的表格可橫向捲動；`ExpandTables`（預設開啟）加上把表格蓋在視窗上放大的按鈕 | ✓ | ✓ |
| 點開圖片 | `ZoomImages` 讓圖片以原尺寸蓋在視窗上，可縮放與平移；宿主也可改用自己的方式顯示。儲存按鈕可存下原始檔 | ✓ | ✓ |
| 螢幕閱讀器與鍵盤 | 讀出標題與其層級、連結、清單、表格與警示；Tab 在連結與按鈕間移動，Enter 開啟連結 | ✓ | ✓ |

細節見下方各節與各檢視器的 README。

- **GitHub Flavored Markdown**：標題、強調、~~刪除線~~、清單與待辦清單、引言、可設定欄位對齊的表格、註腳、
  `:wave:` 這類 emoji 短碼，以及 GitHub 警示區塊（`> [!NOTE]`、`> [!TIP]`、`> [!IMPORTANT]`、`> [!WARNING]`、
  `> [!CAUTION]`）。連到同一段文字中標題的連結，點下後會捲動到該標題。
- **Front matter**，也就是 Hugo、Jekyll、Docusaurus 文章最上方的 YAML（`---`）或 TOML（`+++`）區塊，預設隱藏。
  在 `MarkdownOptions` 設定 `ShowFrontMatter` 後，兩個檢視器與 `MarkdownHtml` 會把它顯示成一個區塊：`title` 以一級標題的樣式呈現，
  `date`、`author` 與 `tags` 在標題下方以一行小字呈現，其餘欄位收在「More」切換鈕後面的清單裡（以 `FrontMatterMoreLabel`
  翻譯），HTML 中則直接展開。值一律是純文字，網址只有在 scheme 被允許時才成為連結，無法讀取的 front matter 以程式碼區塊顯示原文。
  這個區塊不是文字的標題，所以目錄與搜尋都會略過它。`MarkdownFrontMatter.Read` 不必渲染就能讀取欄位，可用來設定視窗或分頁標題；
  `ToPage` 也會以 `title` 欄位作為網頁標題：

  ```csharp
  var frontMatter = MarkdownFrontMatter.Read(markdown);
  window.Title = frontMatter.Title ?? fileName;
  var tags = frontMatter.GetField("tags")?.Items ?? [];
  ```

- **程式碼區塊**顯示語言與複製按鈕，C#、JSON、SQL、XML、JavaScript、Python 等常見語言會有語法上色。宿主可以在 Copy
  旁加上自己的按鈕，例如「插入到游標處」或「執行」，按下時會收到該區塊的程式碼與語言。支援亮色與暗色主題：

  ![暗色主題下的表格與語法上色](docs/images/viewer-code-dark.png)

- **Mermaid 圖表**：流程圖、循序圖、類別圖、狀態圖、ER 圖、甘特圖、圓餅圖，以及
  [Mermaider](https://github.com/nullean/mermaider) 能畫的其他類型，不執行任何腳本，並使用檢視器的文字與連結顏色。
  語法有誤或含 Mermaider 不支援的敘述時，以程式碼顯示。

  ![含中文標籤的流程圖與循序圖](docs/images/viewer-diagrams.png)

- **數學公式**寫法與 GitHub 相同：行內用 `$…$`，獨立成段用 `$$…$$` 或 ` ```math ` 區塊，同樣不執行腳本。
  文中的金額等錢字號維持為文字。

  ![行內公式、分數、總和、分段函數與矩陣](docs/images/viewer-math.png)

- **README 常用的 HTML**，例如 `<div align="center">`、`<details>`、`<sup>`、`<kbd>`、`<img>`，會轉為文字的一部分；
  其他 HTML 會被捨棄，腳本連同內容一併移除。

  ![置中文字、可展開區塊、被移除的腳本與註腳](docs/images/viewer-html.png)

- **安全**：只有允許的 scheme（預設 `http`、`https`、`mailto`）的連結可以點擊，只有允許的 scheme（預設 `https`）
  的圖片會載入。顯示不受信任文字（例如模型回覆）的應用，還可以列出圖片可以載入的主機（`AllowedImageHosts`），
  讓它寫出的圖片只向這些主機發出請求；但瀏覽器仍會跟隨這些主機的重新導向。宿主可以加入自己的 scheme，並決定這類連結要做什麼。
- **串流**：回覆陸續送達時可以反覆設定文字，只有變動到的區塊會重新呈現。設定 `IsStreaming` 時，回覆尚未結束的語法
  （例如還沒收尾的強調、網址還在送達的連結）會先依完成後的樣子呈現，記號不會先出現再跳動。範例的「重播」功能可看到效果。
- **閱讀**：可以像在瀏覽器裡一樣跨區塊選取與複製文字。`Headings` 列出標題供目錄使用，`MarkdownReader` 則直接提供目錄：
  檢視器邊緣的細欄，以及可浮在文字上或釘選在旁邊的標題清單，並標示正在閱讀的章節。`ZoomImages` 讓圖片以原尺寸開啟，可縮放與平移；太寬的表格可用角落的按鈕蓋在視窗上放大。
- **文件內搜尋**：Avalonia 檢視器按 Ctrl+F（⌘F）叫出搜尋列，Blazor 檢視器可用瀏覽器原生搜尋；兩邊都有相同的 API，
  供宿主接上自己的搜尋框（Avalonia 為 `Find`，Blazor 為 `FindAsync`）。
- **無障礙**：兩個檢視器都會讓螢幕閱讀器讀出標題與其層級、連結、清單、表格與警示，並可用 Tab 與 Enter 移到連結並開啟。

各檢視器的用法見各套件的 README：
[Avalonia](src/Polhem.Markdown.Avalonia/README.md)、[Blazor](src/Polhem.Markdown.Blazor/README.md)。

## 編輯器

![範例文字在編輯器中，旁邊是呈現它的檢視器](docs/images/editor.png)

`Polhem.Markdown.Avalonia` 與 `Polhem.Markdown.Blazor` 的 `MarkdownEditor` 以原始碼形式編輯 Markdown，旁邊的 `MarkdownViewer` 即時預覽，
不是所見即所得。兩個編輯器上色與編輯的方式相同。

- **依檢視器的解讀為原始碼上色**：記號、標題、強調、行內程式碼、連結與網址、raw HTML、數學公式，
  程式碼區塊則用與檢視器相同的語法上色。
- **格式指令與清單按鍵**：`ApplyFormat`（Blazor 為 `ApplyFormatAsync`）可切換粗體、斜體、刪除線、行內程式碼、連結、圖片、標題、清單、待辦清單、引言與程式碼區塊，
  也能插入表格與分隔線；行內格式的快捷鍵是 Ctrl 或 Cmd 加 B、I、K、E。`CycleHeading`（Blazor 為 `CycleHeadingAsync`）讓一行依序成為一到三級標題，再回到一般文字。Enter 會延續清單，Tab 與 Shift+Tab 調整項目層級；在表格中則在儲存格之間移動並對齊各欄（宿主的選單可呼叫 `FormatTable`，Blazor 為 `FormatTableAsync`）。選取文字時輸入 Markdown 記號（`*`、`_`、`` ` ``、`~`、`[`、`(`）
  會把選取範圍包起來，而不是取代它；在選取文字上貼上網址則會讓它成為連結。
- **依文件結構擴大選取範圍**：`ExpandSelection`（Blazor 為 `ExpandSelectionAsync`）依序擴大到字、句子、整個段落（含手動斷行的每一行）、外層的清單、引言、程式碼區塊或表格、各層章節，最後是整份文件；
  `ShrinkSelection`（Blazor 為 `ShrinkSelectionAsync`）依原路退回。快捷鍵是 Shift+Alt+→ 與 ←，macOS 為 Ctrl+Shift+Cmd+→ 與 ←。
- **工具列**：文字上方的工具列，每種格式、標題循環、復原與重做各一顆按鈕。按鈕標籤預設為英文，宿主可換成自己的；
  設 `ShowToolbar = false` 可隱藏。工具列維持一列：編輯器較窄時，放不下的按鈕收進列尾的選單。
- **與檢視器同步**：編輯器回報畫面最上方的原文位置，也能捲動到指定的原文位置；檢視器能在原文位置與畫面位置之間換算，
  按住 Command 鍵點擊時會要求跳到該處的原文。範例程式把兩者接在一起。
- **原始碼中的連結無法從編輯器開啟**，要從會檢查 scheme 的檢視器開啟。
- **Avalonia 版**建立在 AvaloniaEdit 上，任何主題都能用，不需要宿主提供樣式。宿主可以讀取與設定選取範圍
  （`SelectionStart`、`SelectionLength`、`SelectedText`、`Select`、`SelectionChanged`），並從程式碼取代範圍，
  一個或多個範圍一起取代都只算一個復原步驟（`Replace`）。按 Ctrl+F（⌘F）會在原文上叫出與檢視器相同的搜尋列，
  Ctrl+H（⌥⌘F）多一列取代，可以取代目前這一處或全部，並可選擇大小寫相符、全字相符與正規表示式；宿主也能從自己的選單
  打開，或用程式碼搜尋與取代。宿主也能在範圍上畫自己的標示（底色、底線、刪除線，或直接改變文字顏色），
  標示會跟著編輯移動；還能取得範圍在畫面上的位置（`GetTextBounds`、`ViewChanged`），用來在選取範圍旁放彈出視窗。
  取代也能先以 diff 預覽再決定（`PreviewReplace`）：接受只留下一個復原步驟，拒絕則不留任何步驟，
  而使用者在其他地方的編輯仍各自保有復原步驟。
- **Blazor 版**在原生的 textarea 裡輸入，輸入法與螢幕閱讀器的行為與頁面上其他地方相同；支援 interactive server、WebAssembly
  與 auto 渲染。宿主同樣能讀取與設定選取範圍、以一個復原步驟取代範圍、在範圍上畫標示、取得範圍在畫面上的位置，
  以及先預覽再決定取代，只是方法為非同步（`SelectAsync`、`ReplaceAsync`、`AddMark`、`GetTextBoundsAsync`、
  `PreviewReplaceAsync`）。搜尋列與 Avalonia 版相同，按鍵、選項與找到的結果都一樣（`FindAsync`、
  `ReplaceAllMatchesAsync`、`OpenFindAsync`），取代瀏覽器原生的搜尋，因為原生搜尋找不到 textarea 裡的文字時有時無。宿主自己的編輯選單可以剪下、複製、
  貼上與全選（`CutAsync`、`CopyAsync`、`PasteAsync`、`SelectAllAsync`），沒有選取文字時複製或剪下會取整行，
  與 Avalonia 版相同。

![範例文字在瀏覽器裡的 Blazor 編輯器中，旁邊是檢視器](docs/images/editor-blazor.png)

編輯器的用法見各套件的 README：[Avalonia](src/Polhem.Markdown.Avalonia/README.md)、[Blazor](src/Polhem.Markdown.Blazor/README.md)。

## 存成 HTML

`Polhem.Markdown` 的 `MarkdownHtml` 從與檢視器相同的 model、套用相同的安全政策，把文字輸出成 HTML，讓宿主把文件存成網頁，
或交給平台的 web view 列印成 PDF。

```csharp
// 只有允許的 scheme 會交給 ImageContent，預設只有 https。
var options = new MarkdownOptions { AllowedImageSchemes = { "file" } };

var page = MarkdownHtml.ToPage(markdown, options, new MarkdownHtmlOptions
{
    // 回傳圖片的位元組就以 data: URI 嵌入；回傳 null 則維持連結。
    ImageContent = source => source.IsFile
        ? new MarkdownImageContent("image/png", File.ReadAllBytes(source.LocalPath))
        : null,
});
```

- `ToPage` 輸出外觀與檢視器一致的獨立網頁；`ToFragment` 輸出一個 `div`，放進宿主自己的頁面，頁面需引入 `MarkdownHtml.StyleSheet`。
  未設定 `MarkdownHtmlOptions.Title` 時，網頁標題取 front matter 的 `title`，沒有才取第一個標題。
- `MarkdownHtmlOptions.ShowHeadingRules` 在一、二級標題下畫底線，與檢視器的 `ShowHeadingRules` 相同。
- 標記與 Blazor 檢視器相同：程式碼上色、Mermaid 圖表為 inline SVG、數學式為 MathML，不帶 script。stylesheet 沿用相同的
  `--pmd-*` 變數，匯出的頁面可用同一套方式改主題。
- 圖片預設維持連結，宿主回傳位元組時才嵌入；套件本身不讀檔、也不連網。只有 scheme 被允許的圖片才會詢問宿主，
  所以 `file` 圖片要把 `file` 加進 `AllowedImageSchemes`，相對路徑則要設定 `BaseUri`。

圖片來自網路或其他較慢的來源時，改用 `ToPageAsync` 與 `ToFragmentAsync`，傳入非同步的讀取函式取代 `ImageContent`。
每個允許的來源只詢問一次，一次讀幾張，全部讀完才輸出 HTML：

```csharp
var page = await MarkdownHtml.ToPageAsync(markdown, async (source, token) =>
{
    using var response = await http.GetAsync(source, token);
    return response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType is { } type
        ? new MarkdownImageContent(type, await response.Content.ReadAsByteArrayAsync(token))
        : null;
}, options, cancellationToken: token);
```

## 在 Blazor 列印與存成 PDF

Blazor 套件不產生 PDF。使用者要一份副本時，從瀏覽器列印檢視器，列印對話框也能存成 PDF。文字可以搜尋，字型與表情符號沿用瀏覽器的，
外觀與檢視器一致，而且不需要伺服器，純 WebAssembly 的應用也能用。產生 PDF 位元組只在 Avalonia 套件提供（#188）。

`polhem-markdown.css` 為紙張排版檢視器，凡是列印含檢視器的頁面都會套用：程式碼與表格上的按鈕不印出，程式碼與表格在紙寬內折行，
程式碼區塊、圖表、數學式、表格列與圖片不會被拆到兩頁。`MarkdownViewer.PrintAsync` 只列印檢視器，不印頁面的其他部分。
要不要提供列印由宿主決定。

宿主也可以用 `MarkdownHtml.ToPageAsync` 加幾行 script，提供 HTML 頁面下載：

```razor
@using Polhem.Markdown
@using Polhem.Markdown.Blazor
@inject IJSRuntime JS
@inject HttpClient Http

<button @onclick="() => viewer.PrintAsync()">列印或存成 PDF</button>
<button @onclick="DownloadAsync">下載 HTML</button>
<MarkdownViewer @ref="viewer" Markdown="@markdown" />

@code {
    private MarkdownViewer viewer = default!;
    private string markdown = "# Notes";

    private async Task DownloadAsync()
    {
        // 嵌入圖片，離線開啟也看得到。
        var page = await MarkdownHtml.ToPageAsync(markdown, async (source, token) =>
        {
            using var response = await Http.GetAsync(source, token);
            return response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType is { } type
                ? new MarkdownImageContent(type, await response.Content.ReadAsByteArrayAsync(token))
                : null;
        });
        await JS.InvokeVoidAsync("saveText", "notes.html", "text/html", page);
    }
}
```

```js
// 放在宿主頁面載入的 script 裡：把文字存成檔案，放進瀏覽器的下載。
window.saveText = (name, type, text) => {
  const url = URL.createObjectURL(new Blob([text], { type }));
  const link = Object.assign(document.createElement("a"), { href: url, download: name });
  link.click();
  setTimeout(() => URL.revokeObjectURL(url));
};
```

## 在 Avalonia 存成 PDF

`Polhem.Markdown.Avalonia` 的 `MarkdownPdf` 把文字輸出成 PDF，外觀與 Avalonia 檢視器相同。由 Skia 繪製，文字可以搜尋與複製。
PDF 只嵌入文字所用字型中用到的字形，套件本身不附帶字型。

```csharp
await using var file = File.Create(path);
await MarkdownPdf.WriteAsync(markdown, file, new MarkdownPdfOptions
{
    Paper = MarkdownPdfPaper.Letter,       // 預設 A4
    Title = "版本說明",                     // 預設為第一個標題
    CjkFontFamily = new FontFamily("PingFang TC, Microsoft JhengHei UI, Noto Sans CJK TC"),
    ImageLoader = LoadImageAsync,          // 預設用檢視器自己的載入器
});
```

- 在執行中、有顯示視窗或 view 的應用程式的 UI 執行緒呼叫：套件用自己的檢視器在那裡、畫面之外以淺色主題排版。
- 印在紙上時，程式碼與表格在寬度內折行而不捲動，也不印複製按鈕與表格的展開鈕。換頁落在行、表格列與區塊之間，
  靠近頁底的標題會移到下一頁。
- 網址與郵件連結可以點，文件內的連結（例如指向標題的 `#` 連結）會跳到目標所在的頁面。
- 等到每張圖片都載入、失敗或被擋下才繪製，載入較慢的圖片不會變成空白。
- 沒有指定 `ImageLoader` 時，圖片的讀取方式與檢視器相同，受 `AllowedImageSchemes` 與 `AllowedImageHosts` 限制（預設只讀 `https` 圖片）。
  完全不想讀取時，傳入回傳 `null` 的載入函式，圖片就改顯示替代文字。
- 有些 CJK 字型在 PDF 文字層會把字寫成康熙部首（例如 PingFang 的「一」「人」「心」），這些字會改寫成原本的漢字，
  搜尋 PDF 才找得到。

Blazor 套件不產生 PDF，由瀏覽器列印檢視器，見上一節。

## 範例

`samples/MarkdownGallery` 以 Semi 主題（亮色或暗色）在附目錄的 `MarkdownReader` 中展示每一種節點，並可「重播」：
把文字分段打出來，模擬串流回覆。圖片可點開成原尺寸，Ctrl+F（⌘F）可搜尋文字。打開 Edit 開關，編輯器會出現在檢視器旁邊，兩邊同步捲動；
此時按「Propose change」會以標示把一項修改呈現成 diff，並附上接受與拒絕按鈕，程式碼區塊的「Insert into editor」按鈕則把程式碼插到游標處。
Post 開關會切換到一篇在最上方顯示 front matter 的部落格文章。

```bash
dotnet run --project samples/MarkdownGallery.Desktop
dotnet run --project samples/MarkdownGallery.Blazor
dotnet run --project samples/MarkdownGallery.Wasm
```

Blazor 版 Gallery 顯示同一份文字，方便兩個檢視器並排比對，並有一個使用檢視器搜尋 API 的搜尋框；它的 Edit 與 Post 開關也一樣，Edit 會把 Blazor 編輯器放在檢視器旁邊，標明語言的程式碼區塊則有「Count lines」按鈕。
`MarkdownGallery.Blazor` 以 interactive server 渲染執行；`MarkdownGallery.Wasm` 是同一個頁面跑在獨立的 Blazor WebAssembly
上，完全在瀏覽器裡執行、不需要伺服器。Build CI 會以裁剪（trimming）方式發佈它，Blazor 套件若有改動在裁剪後無法運作，建置就會失敗。

iOS head 需要 iOS workload，所以不在 solution 裡。在 Mac 上建置並於模擬器啟動：

```bash
dotnet build samples/MarkdownGallery.iOS -c Release -p:RuntimeIdentifier=iossimulator-arm64
dotnet build samples/MarkdownGallery.iOS -c Release -t:Run -p:RuntimeIdentifier=iossimulator-arm64 -p:_DeviceName=":v2:udid=<模擬器 UDID>"
```

若建置訊息說 iOS workload 需要另一個 Xcode 版本，建置時以 `DEVELOPER_DIR` 指向該版本。

瀏覽器 head `MarkdownGallery.Browser` 把 Avalonia 版 Gallery 跑在 Avalonia.Browser 上，畫在 canvas 裡。它需要 wasm-tools
workload（`dotnet workload install wasm-tools`），所以同樣不在 solution 裡。canvas 讀不到系統字型，中日韓文字需要一個與 App
放在一起的字型，沒有的話這些字會顯示成方框。字型不在 repository 裡：把 Noto Sans TC（SIL Open Font License）下載到 git 忽略的
`wwwroot/fonts/`，再發佈，並用任何靜態檔案伺服器提供輸出：

```bash
curl -L -o samples/MarkdownGallery.Browser/wwwroot/fonts/NotoSansTC.ttf --create-dirs "https://raw.githubusercontent.com/google/fonts/main/ofl/notosanstc/NotoSansTC%5Bwght%5D.ttf"
dotnet publish samples/MarkdownGallery.Browser -c Release -o browser-gallery
python3 -m http.server 5180 --bind 127.0.0.1 --directory browser-gallery/wwwroot
```

在網址後加上 `?ime-log`，會把每一個鍵盤、組字與輸入事件記錄到瀏覽器的主控台。

## 建置

```bash
dotnet build Polhem.Markdown.slnx --configuration Release
dotnet test Polhem.Markdown.slnx --configuration Release --no-build
```

## 授權

[MIT](LICENSE)
