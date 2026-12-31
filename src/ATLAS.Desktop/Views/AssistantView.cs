using ATLAS.Application.Catalog;
using ATLAS.Application.Intelligence;
using ATLAS.Application.Members;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

/// <summary>AI tools: ask-the-library assistant, book recommendations, and late-return risk radar. All local and explainable.</summary>
public sealed class AssistantView : BaseView
{
    private readonly XtraTabControl _tabs = new() { Dock = DockStyle.Fill };
    // chat
    private readonly MemoEdit _transcript = new() { Dock = DockStyle.Fill };
    private readonly TextEdit _input = new() { Dock = DockStyle.Fill };
    private readonly FlowLayoutPanel _chips = new() { Dock = DockStyle.Top, Height = 46, Padding = new Padding(0, 6, 0, 0), WrapContents = true, AutoScroll = false };
    // recommendations
    private readonly LookUpEdit _book = new() { Width = 320, Margin = new Padding(0, 4, 8, 0) }, _member = new() { Width = 260, Margin = new Padding(0, 4, 8, 0) };
    private readonly GridControl _recGrid; private readonly GridView _recView;
    // risk
    private readonly GridControl _riskGrid; private readonly GridView _riskView;
    private bool _loaded;

    public override string Title => "AI Assistant";

    public AssistantView()
    {
        (_recGrid, _recView) = Ui.CreateGrid();
        (_riskGrid, _riskView) = Ui.CreateGrid();
        var note = new LabelControl { Text = "Local, explainable AI: it answers from your live library data and never invents results.", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 24 };
        note.Appearance.ForeColor = AppTheme.TextMuted; note.Appearance.Options.UseForeColor = true;

        _tabs.TabPages.Add(BuildChatPage());
        _tabs.TabPages.Add(BuildRecommendationPage());
        _tabs.TabPages.Add(BuildRiskPage());
        var host = new Panel { Dock = DockStyle.Fill };
        host.Controls.Add(_tabs); host.Controls.Add(note);
        Compose(host);
    }

    private XtraTabPage BuildChatPage()
    {
        var page = new XtraTabPage { Text = "Ask ATLAS" };
        _transcript.Properties.ReadOnly = true; _transcript.Properties.WordWrap = true; _transcript.Properties.ScrollBars = ScrollBars.Vertical;
        _transcript.Font = AppTheme.Font(10.5f);
        _input.Properties.NullValuePrompt = "Ask in English or Turkish, e.g. \"Geciken kitaplar hangileri?\" or \"Recommend books like Dune\"";
        _input.Font = AppTheme.Font(11);
        _input.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Send(); } };
        var send = Ui.Button("Send", Send, primary: true); send.Dock = DockStyle.Right;
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(0, 8, 0, 0) };
        bottom.Controls.Add(_input); bottom.Controls.Add(send);
        page.Controls.Add(_transcript); page.Controls.Add(bottom); page.Controls.Add(_chips);
        return page;
    }

    private XtraTabPage BuildRecommendationPage()
    {
        var page = new XtraTabPage { Text = "Recommendations" };
        _book.Properties.NullValuePrompt = "Choose a book"; _book.Properties.NullText = ""; _book.Properties.DisplayMember = "Title"; _book.Properties.ValueMember = "Id";
        _book.Properties.Columns.Add(new LookUpColumnInfo("Title", "Title", 260)); _book.Properties.SearchMode = SearchMode.AutoComplete; _book.Properties.AutoSearchColumnIndex = 0;
        _member.Properties.NullValuePrompt = "Choose a member"; _member.Properties.NullText = ""; _member.Properties.DisplayMember = "FullName"; _member.Properties.ValueMember = "Id";
        _member.Properties.Columns.Add(new LookUpColumnInfo("MemberNumber", "No", 70)); _member.Properties.Columns.Add(new LookUpColumnInfo("FullName", "Name", 170));
        _member.Properties.SearchMode = SearchMode.AutoComplete; _member.Properties.AutoSearchColumnIndex = 1;
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(0, 6, 0, 6) };
        bar.Controls.Add(_book);
        var b1 = Ui.Button("Similar books", () => Ui.Safe(this, RecommendForBook), true); b1.Margin = new Padding(0, 0, 18, 0); bar.Controls.Add(b1);
        bar.Controls.Add(_member);
        bar.Controls.Add(Ui.Button("For this member", () => Ui.Safe(this, RecommendForMember)));
        bar.Controls.Add(Ui.Button("Popular", () => Ui.Safe(this, ShowPopular)));
        page.Controls.Add(_recGrid); page.Controls.Add(bar);
        return page;
    }

    private XtraTabPage BuildRiskPage()
    {
        var page = new XtraTabPage { Text = "Late-return risk" };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(0, 6, 0, 6) };
        bar.Controls.Add(Ui.Button("Refresh", () => Ui.Safe(this, LoadRiskAsync), true));
        var info = new LabelControl { Text = "Heuristic score from each member's real loan history: 100 x (late + 2 x overdue now + 0.3) / (loans + 2). Not a trained model.", AutoSizeMode = LabelAutoSizeMode.None, Width = 900, Height = 30, Margin = new Padding(12, 8, 0, 0) };
        info.Appearance.ForeColor = AppTheme.TextMuted; info.Appearance.Options.UseForeColor = true;
        bar.Controls.Add(info);
        _riskView.RowStyle += (_, e) =>
        {
            if (e.RowHandle < 0 || _riskView.GetRow(e.RowHandle) is not MemberRisk r) return;
            if (r.Level == "High") e.Appearance.ForeColor = AppTheme.Danger; else if (r.Level == "Medium") e.Appearance.ForeColor = AppTheme.Warning;
        };
        page.Controls.Add(_riskGrid); page.Controls.Add(bar);
        return page;
    }

    public override async Task RefreshAsync()
    {
        var books = await AppHost.RunAsync(sp => sp.GetRequiredService<CatalogService>().SearchAsync(null));
        var members = await AppHost.RunAsync(sp => sp.GetRequiredService<MemberService>().SearchAsync(null));
        _book.Properties.DataSource = books; _member.Properties.DataSource = members;
        await LoadRiskAsync();
        if (!_loaded)
        {
            _loaded = true;
            Say("ATLAS", "Hello! Ask me about overdue books, fines, availability, who has a book, or say \"recommend books like Dune\". Türkçe de sorabilirsin.");
            ShowChips(AssistantService.StarterQuestions(false).Concat(AssistantService.StarterQuestions(true).Take(2)).ToList());
        }
    }

    private void Say(string who, string text)
    {
        _transcript.Text += (_transcript.Text.Length == 0 ? "" : "\r\n\r\n") + $"{who}: {text.Replace("\n", "\r\n")}";
        _transcript.SelectionStart = _transcript.Text.Length; _transcript.ScrollToCaret();
    }

    private void ShowChips(IReadOnlyList<string> suggestions)
    {
        _chips.Controls.Clear();
        foreach (var s in suggestions.Take(6))
        {
            var chip = new SimpleButton { Text = s, Height = 30, Margin = new Padding(0, 0, 8, 6) };
            chip.Width = TextRenderer.MeasureText(s, chip.Font).Width + 30;
            chip.Click += (_, _) => { _input.Text = s; Send(); };
            _chips.Controls.Add(chip);
        }
    }

    private void Send() => Ui.Safe(this, async () =>
    {
        var text = _input.Text.Trim();
        if (text.Length == 0) return;
        _input.Text = "";
        Say("You", text);
        var reply = await AppHost.RunAsync(sp => sp.GetRequiredService<AssistantService>().AskAsync(text));
        Say("ATLAS", reply.Text);
        ShowChips(reply.Suggestions);
        _input.Focus();
    });

    private async Task RecommendForBook()
    {
        if (_book.EditValue is not int id) { Ui.Info(this, "Choose a book first."); return; }
        BindRecs(await AppHost.RunAsync(sp => sp.GetRequiredService<RecommendationService>().SimilarToBookAsync(id, 10)));
    }

    private async Task RecommendForMember()
    {
        if (_member.EditValue is not int id) { Ui.Info(this, "Choose a member first."); return; }
        BindRecs(await AppHost.RunAsync(sp => sp.GetRequiredService<RecommendationService>().ForMemberAsync(id, 10)));
    }

    private async Task ShowPopular() => BindRecs(await AppHost.RunAsync(sp => sp.GetRequiredService<RecommendationService>().PopularAsync(10)));

    private void BindRecs(List<Recommendation> recs)
    {
        _recGrid.DataSource = recs;
        Ui.HideColumns(_recView, "BookId");
        Ui.Caption(_recView, "Score", "Match %"); Ui.Caption(_recView, "AvailableCopies", "Available");
        _recView.BestFitColumns();
        if (recs.Count == 0) Ui.Info(this, "No recommendations found for this selection.");
    }

    private async Task LoadRiskAsync()
    {
        _riskGrid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<RiskService>().ListAsync(300));
        Ui.HideColumns(_riskView, "MemberId");
        Ui.Caption(_riskView, "MemberNumber", "No"); Ui.Caption(_riskView, "TotalLoans", "Loans"); Ui.Caption(_riskView, "LateReturns", "Late returns");
        Ui.Caption(_riskView, "OverdueNow", "Overdue now");
        _riskView.BestFitColumns();
    }
}
