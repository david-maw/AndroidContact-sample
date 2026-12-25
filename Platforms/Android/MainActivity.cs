using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Provider;

namespace AndroidContact;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private const int PickContactRequestCode = 9142;
    private static TaskCompletionSource<(Android.Net.Uri?, string[]?)>? _pendingContactRequest;
    private static string[]? _pendingProjection = null;

    public static Task<(Android.Net.Uri?, string[]?)> PickContactAsync()
    {
        // This API must be started from a live activity because it launches the Android contact picker UI.
        var activity = Platform.CurrentActivity ?? throw new InvalidOperationException("No current Android activity is available.");

        // Guard against overlapping requests because this class tracks a single pending picker operation.
        if (_pendingContactRequest is not null)
        {
            throw new InvalidOperationException("A contact picker request is already in progress.");
        }

        Intent intent;

        if (OperatingSystem.IsAndroidVersionAtLeast(37))
        {
            // Android 17 (aka SDK37): use the privacy-first contact session picker.
            intent = new Intent(ContactsPickerSessionContract.ActionPickContacts);
            var requestedFields = new List<string>
            {
                ContactsContract.CommonDataKinds.StructuredName.ContentItemType,
                ContactsContract.CommonDataKinds.Nickname.ContentItemType,
                ContactsContract.CommonDataKinds.Email.ContentItemType
            };
            intent.PutStringArrayListExtra(
                ContactsPickerSessionContract.ExtraPickContactsRequestedDataFields,
                requestedFields);
            intent.PutExtra(ContactsPickerSessionContract.ExtraPickContactsMatchAllDataFields, false);
            intent.PutExtra(ContactsPickerSessionContract.ExtraPickContactsSelectionLimit, 1);
            intent.PutExtra(Intent.ExtraAllowMultiple, false);
            _pendingProjection =
            [
                ContactsContract.Contacts.InterfaceConsts.DisplayNamePrimary,
                ContactsContract.Data.InterfaceConsts.Mimetype,
                ContactsContract.CommonDataKinds.StructuredName.GivenName,
                ContactsContract.CommonDataKinds.StructuredName.MiddleName,
                ContactsContract.CommonDataKinds.StructuredName.FamilyName,
                ContactsContract.CommonDataKinds.Nickname.Name,
                ContactsContract.CommonDataKinds.Email.Address,
                ContactsContract.CommonDataKinds.Email.InterfaceConsts.Type,
                ContactsContract.CommonDataKinds.Email.InterfaceConsts.Label
            ];
        }
        else
        {
            // Older Android: use the legacy picker behavior - alas we must choose either to show all contacts
            // and not return email addresses if they have them, or show only contacts with email addresses but return the email address.
            intent = new Intent(Intent.ActionPick, ContactsContract.Contacts.ContentUri);
            // Add the line below if you want to select only contacts with an email address.
            //intent.SetType(ContactsContract.CommonDataKinds.Email.ContentType); // This will also return the address
            _pendingProjection =
            [
                ContactsContract.Contacts.InterfaceConsts.DisplayNamePrimary,
            //    ContactsContract.CommonDataKinds.Email.Address,
            //    ContactsContract.CommonDataKinds.Email.InterfaceConsts.Type,
            //    ContactsContract.CommonDataKinds.Email.InterfaceConsts.Label
            ];
        }

        Android.Util.Log.Debug("AndroidContact", $"Launching contact picker with action {intent.Action}");

        // Bridge the callback-based result API to an awaitable Task for the MAUI UI code.
        _pendingContactRequest = new TaskCompletionSource<(Android.Net.Uri?, string[]?)>();

        try
        {
            activity.StartActivityForResult(intent, PickContactRequestCode);
            return _pendingContactRequest.Task;
        }
        catch (ActivityNotFoundException)
        {
            _pendingContactRequest = null;
            throw new InvalidOperationException("No activity is available to pick contacts.");
        }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        if (requestCode == PickContactRequestCode)
        {
            var pendingRequest = _pendingContactRequest;
            _pendingContactRequest = null;

            if (pendingRequest is not null)
            {
                var selectedUri = resultCode == Result.Ok ? data?.Data : null;
                Android.Util.Log.Debug("AndroidContact", selectedUri is null
                    ? "Contact picker returned no session URI"
                    : $"Contact picker returned URI {selectedUri}");
                pendingRequest.TrySetResult((selectedUri, _pendingProjection));
            }

            return;
        }

        base.OnActivityResult(requestCode, resultCode, data);
    }
}

