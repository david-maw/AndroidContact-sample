#if ANDROID
using Android.Provider;
using AndroidContact.Platforms.Android;
#endif

namespace AndroidContact;

public partial class MainPage : ContentPage
{
    int count = 0;

    public MainPage()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Updates the counter button text and announces the updated count when the counter is clicked.
    /// This all exists mostly as an easy test that the app is responsive.
    /// </summary>
    /// <param name="sender">The object that raised the click event.</param>
    /// <param name="e">The event arguments associated with the click event.</param>
    private void OnCounterClicked(object? sender, EventArgs e)
    {
        count++;

        if (count == 1)
            CounterBtn.Text = $"Clicked {count} time";
        else
            CounterBtn.Text = $"Clicked {count} times";

        SemanticScreenReader.Announce(CounterBtn.Text);
    }

    private async void OnPickContactClicked(object? sender, EventArgs e)
    {
#if ANDROID
        try
        {
            var (contactUri, projection) = await MainActivity.PickContactAsync();
            if (contactUri is null)
            {
                PickedContactLabel.Text = "No contact selected";
                return;
            }

            static string FormatField(string? value) => string.IsNullOrWhiteSpace(value) ? "(not available)" : value;

            var selectedContact = ContactManagement.GetSelectedContactDetails(contactUri, projection);
            PickedContactLabel.Text = $"Email: {FormatField(selectedContact.EmailAddress)}\n"
                + $"First Name: {FormatField(selectedContact.FirstName)}\n"
                + $"Middle Name: {FormatField(selectedContact.MiddleName)}\n"
                + $"Nickname: {FormatField(selectedContact.Nickname)}\n"
                + $"Last Name: {FormatField(selectedContact.LastName)}";
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Contact Picker", ex.Message, "OK");
        }
#else
        await DisplayAlertAsync("Contact Picker", "This button is only available on Android.", "OK");
#endif
    }
}

