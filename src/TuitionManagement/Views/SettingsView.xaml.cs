namespace TuitionManagement.Views;

public partial class SettingsView : ContentView
{
    private bool? _isCompact;

    public SettingsView() => InitializeComponent();

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;
        var compact = width < Responsive.CompactBreakpoint;
        if (_isCompact == compact) return;
        _isCompact = compact;
        ApplyLayout(compact);
    }

    private void ApplyLayout(bool compact)
    {
        if (compact)
        {
            // Labels go above their fields and entries fill the width,
            // otherwise the fixed-width entries overflow the card on phones.
            AccountGrid.ColumnDefinitions = Responsive.StarColumns(1);
            AccountGrid.RowDefinitions = Responsive.AutoRows(4);
            Responsive.Stack(AccountGrid);

            PreferencesGrid.ColumnDefinitions = Responsive.StarColumns(1);
            PreferencesGrid.RowDefinitions = Responsive.AutoRows(4);
            Responsive.Stack(PreferencesGrid);
            SetEntryWidth(DefaultYearEntry, null);
            SetEntryWidth(ServerAddressEntry, null);

            SmsGrid.ColumnDefinitions = Responsive.StarColumns(1);
            SmsGrid.RowDefinitions = Responsive.AutoRows(6);
            Responsive.Stack(SmsGrid);
            SetEntryWidth(SmsGatewayEntry, null);
            SetEntryWidth(SmsAuthKeyEntry, null);
            SetEntryWidth(SmsSenderIdEntry, null);

            WaGrid.ColumnDefinitions = Responsive.StarColumns(1);
            WaGrid.RowDefinitions = Responsive.AutoRows(6);
            Responsive.Stack(WaGrid);
            SetEntryWidth(WaGatewayEntry, null);
            SetEntryWidth(WaAuthKeyEntry, null);
            SetEntryWidth(WaSenderIdEntry, null);

            PasswordGrid.ColumnDefinitions = Responsive.StarColumns(1);
            PasswordGrid.RowDefinitions = Responsive.AutoRows(6);
            Responsive.Stack(PasswordGrid);
            SetEntryWidth(CurrentPasswordEntry, null);
            SetEntryWidth(NewPasswordEntry, null);
            SetEntryWidth(ConfirmPasswordEntry, null);
        }
        else
        {
            AccountGrid.ColumnDefinitions = Responsive.Columns(Responsive.Fixed(160), Responsive.Star());
            AccountGrid.RowDefinitions = Responsive.AutoRows(2);
            Responsive.Place(AccountGrid, (0, 0, 1), (0, 1, 1), (1, 0, 1), (1, 1, 1));

            var labelColumn = Responsive.Columns(Responsive.Fixed(200), Responsive.Star());

            PreferencesGrid.ColumnDefinitions = labelColumn;
            PreferencesGrid.RowDefinitions = Responsive.AutoRows(2);
            Responsive.Place(PreferencesGrid, (0, 0, 1), (0, 1, 1), (1, 0, 1), (1, 1, 1));
            SetEntryWidth(DefaultYearEntry, 200);
            SetEntryWidth(ServerAddressEntry, 300);

            SmsGrid.ColumnDefinitions = labelColumn;
            SmsGrid.RowDefinitions = Responsive.AutoRows(3);
            Responsive.Place(SmsGrid,
                (0, 0, 1), (0, 1, 1),
                (1, 0, 1), (1, 1, 1),
                (2, 0, 1), (2, 1, 1));
            SetEntryWidth(SmsGatewayEntry, 420);
            SetEntryWidth(SmsAuthKeyEntry, 300);
            SetEntryWidth(SmsSenderIdEntry, 200);

            WaGrid.ColumnDefinitions = labelColumn;
            WaGrid.RowDefinitions = Responsive.AutoRows(3);
            Responsive.Place(WaGrid,
                (0, 0, 1), (0, 1, 1),
                (1, 0, 1), (1, 1, 1),
                (2, 0, 1), (2, 1, 1));
            SetEntryWidth(WaGatewayEntry, 420);
            SetEntryWidth(WaAuthKeyEntry, 300);
            SetEntryWidth(WaSenderIdEntry, 200);

            PasswordGrid.ColumnDefinitions = labelColumn;
            PasswordGrid.RowDefinitions = Responsive.AutoRows(3);
            Responsive.Place(PasswordGrid,
                (0, 0, 1), (0, 1, 1),
                (1, 0, 1), (1, 1, 1),
                (2, 0, 1), (2, 1, 1));
            SetEntryWidth(CurrentPasswordEntry, 300);
            SetEntryWidth(NewPasswordEntry, 300);
            SetEntryWidth(ConfirmPasswordEntry, 300);
        }
    }

    private static void SetEntryWidth(Entry entry, double? width)
    {
        entry.WidthRequest = width ?? -1;
        entry.HorizontalOptions = width is null ? LayoutOptions.Fill : LayoutOptions.Start;
    }
}
