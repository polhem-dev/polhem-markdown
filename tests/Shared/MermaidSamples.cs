using Mermaider.Models;

namespace Polhem.Markdown.Tests.Shared;

/// <summary>
/// A diagram of every type Mermaider draws, keyed by its type, with Chinese labels in some. A test in
/// Polhem.Markdown.UnitTests fails when Mermaider adds a type that has no sample here, so the tests that draw every sample
/// in each viewer cover it too.
/// </summary>
internal static class MermaidSamples
{
    public static IReadOnlyDictionary<DiagramType, string> All { get; } = new Dictionary<DiagramType, string>
    {
        [DiagramType.Flowchart] = """
            flowchart TD
              A[開啟檔案] --> B{是 Markdown?}
              B -- 是 --> C[解析文件]
              B -- 否 --> D[顯示錯誤]
              subgraph Render
                C --> E[排版]
              end
              E --> F([顯示預覽])
              classDef hot fill:#f96,stroke:#333
              class D hot
            """,
        [DiagramType.Sequence] = """
            sequenceDiagram
              participant U as 使用者
              participant A as App
              U->>A: request
              A-->>U: response
              alt invalid key
                A-->>U: error
              end
            """,
        [DiagramType.Class] = """
            classDiagram
              class MermaidDiagram {
                +TryRender(code) DiagramSvg
              }
              class DiagramSvg {
                +double Width
                +double Height
              }
              MermaidDiagram ..> DiagramSvg
            """,
        [DiagramType.State] = """
            stateDiagram-v2
              state "草稿" as Draft
              [*] --> Draft
              Draft --> Review: open PR
              Review --> Draft: changes requested
              Review --> [*]
            """,
        [DiagramType.Er] = """
            erDiagram
              USER ||--o{ DOCUMENT : owns
              DOCUMENT }o--o{ TAG : tagged
              USER {
                string id PK
                string name
              }
            """,
        [DiagramType.GitGraph] = """
            gitGraph
              commit id: "init"
              branch feature
              checkout feature
              commit id: "add parser"
              checkout main
              merge feature
              commit id: "release" tag: "v1.0.0"
            """,
        [DiagramType.C4] = """
            C4Context
              title System context
              Person(user, "使用者")
              System(app, "App", "A Markdown editor")
              System_Ext(llm, "Model API")
              Rel(user, app, "reads and edits")
              Rel(app, llm, "sends prompts", "HTTPS")
            """,
        [DiagramType.Gantt] = """
            gantt
              title Release plan
              dateFormat YYYY-MM-DD
              section Build
              Parser :a1, 2026-12-07, 10d
              Tests :a2, after a1, 5d
              section Release
              Publish :milestone, after a2, 0d
            """,
        [DiagramType.Block] = """
            block-beta
              columns 3
              ui["UI"]:3
              vm["ViewModel"] svc["Services"] store["Storage"]
            """,
        [DiagramType.Architecture] = """
            architecture-beta
              group app(cloud)[App]
              service ui(server)[UI] in app
              service files(disk)[Files] in app
              service llm(internet)[Model]
              ui:B --> T:files
              ui:R --> L:llm
            """,
        [DiagramType.Timeline] = """
            timeline
              title 版本歷程
              0.1.0 : first release
              0.2.0 : diagrams
                    : math
            """,
        [DiagramType.Mindmap] = """
            mindmap
              root((Viewer))
                Read
                  Outline
                  Find
                Edit
            """,
        [DiagramType.Requirement] = """
            requirementDiagram
              requirement login_req {
                id: 1
                text: Sign in with OAuth
                risk: medium
                verifymethod: test
              }
              element auth_service {
                type: service
              }
              auth_service - satisfies -> login_req
            """,
        [DiagramType.Pie] = """
            pie title 測試分佈
              "Unit" : 312
              "Integration" : 48
              "UI" : 15
            """,
        [DiagramType.XyChart] = """
            xychart-beta
              title "Build time (s)"
              x-axis [v0.1, v0.2, v0.3]
              y-axis "s" 0 --> 120
              bar [95, 80, 62]
              line [95, 80, 62]
            """,
        [DiagramType.Quadrant] = """
            quadrantChart
              title Priorities
              x-axis Low cost --> High cost
              y-axis Low impact --> High impact
              quadrant-1 Plan
              quadrant-2 Now
              quadrant-3 Later
              quadrant-4 Never
              Cache: [0.7, 0.8]
              Logs: [0.2, 0.3]
            """,
        [DiagramType.Sankey] = """
            sankey-beta
            Requests,Success,820
            Requests,Client error,120
            Requests,Server error,60
            """,
        [DiagramType.Journey] = """
            journey
              title First use
              section Install
                Download: 4: User
                Skip the warning: 2: User
              section Use
                Open a file: 5: User
            """,
        [DiagramType.Packet] = """
            packet-beta
              title TCP header
              0-15: "Source Port"
              16-31: "Destination Port"
              32-63: "Sequence Number"
            """,
        [DiagramType.Kanban] = """
            kanban
              todo[待辦]
                t1[Diagrams]
              doing[In progress]
                t2[Installer]
              done[Done]
                t3[Release]
            """,
        [DiagramType.Radar] = """
            radar-beta
              title Editors
              axis r["Read"], e["Edit"], d["Diagrams"]
              curve p["One"]{4, 4, 2}
              curve g["Two"]{4, 2, 5}
              max 5
              min 0
            """,
        [DiagramType.Treemap] = """
            treemap-beta
            "Root"
                "A": 10
                "B": 20
            """,
        [DiagramType.Venn] = """
            venn-beta
              set A
              set B
              union A,B
            """,
        [DiagramType.TreeView] = """
            treeView-beta
              src
                a.cs
                b.cs
            """,
    };

    /// <summary>The samples as theory data: the type's name and the diagram.</summary>
    public static TheoryData<string, string> Data
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var (type, code) in All)
            {
                data.Add(type.ToString(), code);
            }
            return data;
        }
    }
}
