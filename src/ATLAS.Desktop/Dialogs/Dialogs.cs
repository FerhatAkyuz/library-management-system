using ATLAS.Application.Auth;
using ATLAS.Application.Catalog;
using ATLAS.Application.Fines;
using ATLAS.Application.Members;
using ATLAS.Application.Reservations;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Domain.Enums;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Dialogs;

public sealed class ChangePasswordDialog : FormDialog
{
    private readonly TextEdit _current = new(), _new = new(), _repeat = new();
    public ChangePasswordDialog() : base("Change password")
    {
        _current.Properties.UseSystemPasswordChar = _new.Properties.UseSystemPasswordChar = _repeat.Properties.UseSystemPasswordChar = true;
        AddRow("Current password", _current); AddRow("New password", _new); AddRow("Repeat new", _repeat);
    }
    protected override async Task<bool> SaveAsync()
    {
        if (_new.Text != _repeat.Text) { Ui.Error(this, "New passwords do not match."); return false; }
        var r = await AppHost.RunAsync(sp => sp.GetRequiredService<AuthService>().ChangePasswordAsync(_current.Text, _new.Text));
        return Ui.Check(this, r);
    }
}

public sealed class CreateUserDialog : FormDialog
{
    private readonly TextEdit _user = new(), _name = new(), _email = new(), _pass = new();
    private readonly ComboBoxEdit _role = new();
    public CreateUserDialog() : base("Create user")
    {
        _pass.Properties.UseSystemPasswordChar = true;
        _role.Properties.Items.AddRange(RoleNames.All); _role.Properties.TextEditStyle = TextEditStyles.DisableTextEditor; _role.SelectedIndex = 2;
        AddRow("Username", _user); AddRow("Display name", _name); AddRow("Email", _email); AddRow("Password", _pass); AddRow("Role", _role);
    }
    protected override async Task<bool> SaveAsync()
    {
        var r = await AppHost.RunAsync(sp => sp.GetRequiredService<AuthService>().CreateUserAsync(_user.Text, _name.Text, _email.Text, _pass.Text, [(string)_role.SelectedItem!]));
        return Ui.Check(this, r);
    }
}

public sealed class BookEditDialog : FormDialog
{
    private readonly int? _id;
    private readonly TextEdit _title = new(), _isbn = new(), _authors = new(), _category = new(), _publisher = new();
    private readonly SpinEdit _year = new();
    private readonly MemoEdit _desc = new();

    public BookEditDialog(BookListItem? existing = null, string? description = null) : base(existing is null ? "Add book" : "Edit book", 540)
    {
        _id = existing?.Id;
        _year.Properties.MinValue = 0; _year.Properties.MaxValue = DateTime.UtcNow.Year + 1; _year.Properties.IsFloatValue = false;
        _authors.Properties.NullValuePrompt = "Comma separated, e.g. Frank Herbert";
        AddRow("Title *", _title); AddRow("ISBN", _isbn); AddRow("Authors", _authors); AddRow("Category", _category);
        AddRow("Publisher", _publisher); AddRow("Publication year", _year); AddRow("Description", _desc, 80);
        if (existing is not null)
        {
            _title.Text = existing.Title; _isbn.Text = existing.Isbn; _authors.Text = existing.Authors; _category.Text = existing.Category;
            _publisher.Text = existing.Publisher; _year.Value = existing.PublicationYear ?? 0; _desc.Text = description ?? "";
        }
    }

    protected override async Task<bool> SaveAsync()
    {
        var year = (int)_year.Value;
        var input = new BookInput(_id, _title.Text, _isbn.Text, _authors.Text, _category.Text, _publisher.Text, year == 0 ? null : year, _desc.Text, null);
        var r = await AppHost.RunAsync(sp => sp.GetRequiredService<CatalogService>().SaveBookAsync(input));
        return Ui.Check(this, r);
    }
}

public sealed class AddCopiesDialog : FormDialog
{
    private readonly int _bookId;
    private readonly SpinEdit _count = new() { Value = 1 };
    private readonly TextEdit _shelf = new();
    public AddCopiesDialog(int bookId) : base("Add copies")
    {
        _bookId = bookId; _count.Properties.MinValue = 1; _count.Properties.MaxValue = 100; _count.Properties.IsFloatValue = false;
        AddRow("Number of copies", _count); AddRow("Shelf location", _shelf);
    }
    protected override async Task<bool> SaveAsync() =>
        Ui.Check(this, await AppHost.RunAsync(sp => sp.GetRequiredService<CatalogService>().AddCopiesAsync(_bookId, (int)_count.Value, _shelf.Text)));
}

public sealed class MemberEditDialog : FormDialog
{
    private readonly int? _id;
    private readonly TextEdit _name = new(), _email = new(), _phone = new();
    private readonly MemoEdit _address = new();
    public MemberEditDialog(MemberListItem? existing = null) : base(existing is null ? "Add member" : "Edit member")
    {
        _id = existing?.Id;
        AddRow("Full name *", _name); AddRow("Email", _email); AddRow("Phone", _phone); AddRow("Address", _address, 70);
        if (existing is not null) { _name.Text = existing.FullName; _email.Text = existing.Email; _phone.Text = existing.Phone; }
    }
    protected override async Task<bool> SaveAsync() =>
        Ui.Check(this, await AppHost.RunAsync(sp => sp.GetRequiredService<MemberService>().SaveAsync(new MemberInput(_id, _name.Text, _email.Text, _phone.Text, _address.Text))));
}

public sealed class PayFineDialog : FormDialog
{
    private readonly int _fineId;
    private readonly SpinEdit _amount = new();
    private readonly ComboBoxEdit _method = new();
    public PayFineDialog(int fineId, decimal outstanding) : base("Record payment")
    {
        _fineId = fineId;
        _amount.Properties.MinValue = 0.01m; _amount.Properties.MaxValue = outstanding; _amount.Properties.Increment = 0.5m;
        _amount.Properties.DisplayFormat.FormatString = "N2"; _amount.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _amount.Value = outstanding;
        _method.Properties.Items.AddRange(Enum.GetNames<PaymentMethod>()); _method.SelectedIndex = 0; _method.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        AddRow($"Amount (due {outstanding:N2})", _amount); AddRow("Method", _method);
    }
    protected override async Task<bool> SaveAsync() =>
        Ui.Check(this, await AppHost.RunAsync(sp => sp.GetRequiredService<FineService>()
            .PayAsync(_fineId, _amount.Value, Enum.Parse<PaymentMethod>((string)_method.SelectedItem!))));
}

public sealed class WaiveFineDialog : FormDialog
{
    private readonly int _fineId;
    private readonly MemoEdit _reason = new();
    public WaiveFineDialog(int fineId) : base("Waive fine") { _fineId = fineId; AddRow("Reason *", _reason, 80); }
    protected override async Task<bool> SaveAsync() =>
        Ui.Check(this, await AppHost.RunAsync(sp => sp.GetRequiredService<FineService>().WaiveAsync(_fineId, _reason.Text)));
}

public sealed class NewReservationDialog : FormDialog
{
    private readonly LookUpEdit _book = new(), _member = new();
    public NewReservationDialog(List<BookListItem> books, List<MemberListItem> members) : base("New reservation", 520)
    {
        Setup(_book, books, nameof(BookListItem.Title), nameof(BookListItem.Id), "Title");
        Setup(_member, members, nameof(MemberListItem.FullName), nameof(MemberListItem.Id), "MemberNumber", "FullName");
        AddRow("Book (no copy available)", _book); AddRow("Member", _member);
    }
    private static void Setup(LookUpEdit e, object data, string display, string value, params string[] cols)
    {
        e.Properties.DataSource = data; e.Properties.DisplayMember = display; e.Properties.ValueMember = value;
        foreach (var c in cols) e.Properties.Columns.Add(new LookUpColumnInfo(c));
        e.Properties.ShowHeader = false; e.Properties.NullText = ""; e.Properties.SearchMode = SearchMode.AutoComplete; e.Properties.AutoSearchColumnIndex = cols.Length - 1;
    }
    protected override async Task<bool> SaveAsync()
    {
        if (_book.EditValue is not int b || _member.EditValue is not int m) { Ui.Error(this, "Select a book and a member."); return false; }
        return Ui.Check(this, await AppHost.RunAsync(sp => sp.GetRequiredService<ReservationService>().CreateAsync(b, m)));
    }
}
