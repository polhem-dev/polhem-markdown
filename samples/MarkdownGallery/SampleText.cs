namespace MarkdownGallery;

/// <summary>
/// The texts the galleries show: <see cref="Markdown"/>, a reply that uses every kind of node the viewers draw and the
/// cases the safety policy handles, and <see cref="Post"/>, a blog post with front matter.
/// </summary>
internal static class SampleText
{
    /// <summary>
    /// A post as a static site generator such as Hugo or Jekyll reads it, its front matter shown with
    /// <c>MarkdownOptions.ShowFrontMatter</c> (polhem-dev/polhem-markdown#195).
    /// </summary>
    public const string Post = """
        ---
        title: "Shipping the order form"
        date: 2026-11-30
        author: Polhem team
        tags: [release, forms, markdown]
        description: >-
          How the order form went from a draft in a reply
          to the form the warehouse uses every day.
        draft: false
        canonical: https://example.com/posts/order-form
        cover:
          image: /images/order-form.png
          alt: The order form on a tablet
        ---
        The title, the date, the author and the tags above come from the post's front matter. The other fields are behind
        **More**, and a field that cannot be read would show as code instead.

        ## What changed

        - Orders are numbered when they are saved.
        - Totals round to two places.

        ## Next

        Read the [release notes](https://github.com/polhem-dev/polhem-markdown) for the details.
        """;

    public const string Markdown = """
        # Order form draft

        [![build passing](https://img.shields.io/badge/build-passing-brightgreen)](https://github.com/polhem-dev/polhem-markdown)

        I drafted the **order** form from your document. It has *three* sections and uses `ft_order` as its table.
        See the [Markdig project](https://github.com/xoofx/markdig) for the syntax, or open the
        [order form](polhem:form/order?id=7) directly.

        請確認**「必填」**欄位是否正確。The [fields](#fields) are listed below.

        ## Fields

        1. Order number, read only
        2. Customer, a lookup to `ft_customer`
           - shows the customer name
           - fills in the address
        3. Order date

        Still to do:

        - [x] Add the ~~customer code~~ customer lookup
        - [ ] Check the rounding of the amount

        > The quantity and the unit price are multiplied into the amount,
        > which is rounded to two decimals.[^rounding]

        > [!NOTE]
        > The order number is assigned when the form is saved.

        > [!TIP]
        > Press F4 in the customer field to search.

        > [!IMPORTANT]
        > Every order needs a customer.

        > [!WARNING]
        > Changing the unit price recalculates every line.

        > [!CAUTION]
        > Deleting an order cannot be undone.

        | Field      | Type    | Required |
        |:-----------|:-------:|---------:|
        | order_no   | String  | yes      |
        | order_date | Date    | yes      |
        | amount     | Decimal | no       |

        ```csharp
        var amount = decimal.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero); // a long line that scrolls sideways instead of wrapping
        ```

        The form definition it produces:

        ```json
        { "table": "ft_order", "readOnly": ["order_no"], "rounding": 2, "audit": true }
        ```

        The order goes through these steps:

        ```mermaid
        flowchart TD
            A([New order]) --> B[Check the customer]
            B --> C{Credit OK?}
            C -->|yes| D[Reserve stock]
            C -->|no| E[Hold]
            D --> F((Done))
        ```

        ```mermaid
        flowchart LR
            A([訂單建立]) --> B{客戶信用<br/>是否足夠}
            B -->|是| C[保留庫存]
            B -.->|否| D{{暫停}}
            C ==> E((完成))
            D -->|補件後| B
        ```

        ```mermaid
        sequenceDiagram
            participant U as User
            participant F as Order form
            participant S as Server
            U->>F: Save
            F->>S: Validate the order
            Note over F,S: The amount is recalculated on the server
            S-->>F: Order number 7
            F->>F: Refresh the fields
            F-->>U: Saved
            Note right of U: Done
        ```

        Class, state, entity relationship and other diagram types are drawn too:

        ```mermaid
        classDiagram
            class Order {
                +string Number
                +decimal Amount
                +Save() bool
            }
            class OrderLine {
                +string Product
                +int Quantity
            }
            Order "1" *-- "many" OrderLine
        ```

        ```mermaid
        stateDiagram-v2
            [*] --> Draft
            Draft --> Submitted: submit
            Submitted --> Approved: approve
            Submitted --> Draft: return
            Approved --> [*]
        ```

        ```mermaid
        erDiagram
            CUSTOMER ||--o{ ORDER : places
            ORDER ||--|{ ORDER_LINE : contains
        ```

        ```mermaid
        pie title Orders by region
            "North" : 42
            "South" : 58
        ```

        A diagram with a syntax error shows as code:

        ```mermaid
        flowchart TD
            A[Unclosed --> B
        ```

        ## Images

        A screenshot shown smaller than it is opens at full size with a click, where it zooms and pans:

        ![The viewer drawing diagrams](https://raw.githubusercontent.com/polhem-dev/polhem-markdown/main/docs/images/viewer-diagrams.png)

        ## Math

        Euler's identity $e^{i\pi} + 1 = 0$ sits in a line, prices such as $5 and $10 stay text, and a formula can stand on
        its own:

        $$
        x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}, \qquad \sum_{n=1}^{\infty} \frac{1}{n^2} = \frac{\pi^2}{6}
        $$

        ```math
        f(x) = \begin{cases} x^2 & \text{if } x \ge 0 \\ -x & \text{otherwise} \end{cases}, \quad
        A = \begin{pmatrix} 1 & 2 \\ 3 & 4 \end{pmatrix}, \quad \lim_{h \to 0} \frac{f(x+h) - f(x)}{h}
        ```

        <div align="center">

        The HTML README files use works: <b>bold</b>, x<sup>2</sup>, H<sub>2</sub>O, <kbd>Ctrl</kbd> + <kbd>C</kbd>.

        </div>

        <details>
        <summary>Click to open</summary>

        A section the reader opens, with **Markdown** inside.

        </details>

        Any other HTML is dropped: <span onclick="alert(1)">this text</span> stays and <script>alert(1)</script> goes, a [script link](javascript:alert(1))
        cannot be clicked, and an image the viewer cannot load shows its alternative text: ![a logo](https://example.com/logo.png).
        A line can end with a hard break\
        like this one.

        ---

        That's all for now. :wave:

        [^rounding]: Halves round away from zero, so 2.345 becomes 2.35. See the [fields](#fields) for the columns.
        """;
}
