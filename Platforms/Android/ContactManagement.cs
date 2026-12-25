using Android.Provider;
using System.Diagnostics;

namespace AndroidContact.Platforms.Android;

internal class ContactManagement
{
    public static SelectedContactDetails GetSelectedContactDetails(global::Android.Net.Uri sessionUri, string[]? projection)
    {
        // Contact details are read from the one-time session URI returned by ACTION_PICK_CONTACTS.
        var activity = Platform.CurrentActivity;
        if (activity?.ContentResolver is null)
        {
            throw new InvalidOperationException("Unable to access Android contact data.");
        }

        using var cursor = activity.ContentResolver.Query(sessionUri, projection, null, null, null);
        if (cursor is null || !cursor.MoveToFirst())
        {
            throw new InvalidOperationException("Unable to read the selected contact.");
        }

        string? firstName = null;
        string? middleName = null;
        string? lastName = null;
        string? nickname = null;
        string? displayName = null;
        var emailAddresses = new List<string>();

        // loop through the cursor rows to extract contact details, primarily based on MIME types
        do
        {
            displayName ??= GetStringByColumnName(cursor, ContactsContract.Contacts.InterfaceConsts.DisplayNamePrimary)
                ?? GetStringByColumnName(cursor, ContactsContract.Contacts.InterfaceConsts.DisplayName);

            var mimeType = GetStringByColumnName(cursor, ContactsContract.Data.InterfaceConsts.Mimetype);

            if (string.IsNullOrEmpty(mimeType))
                Debug.WriteLine("Cursor has no MIME type for this row.");
            else
                Debug.WriteLine($"Cursor points to MIME type: {mimeType}.");
#if DEBUG
            // Debugging: Log the in-use column names and values in the cursor for inspection.
            var columnNames = cursor.GetColumnNames();
            if (columnNames is string[] names && names.Length > 0)
            {
                Debug.WriteLine($"Cursor has {names.Length} columns:");
                foreach (var name in columnNames.OrderBy(name => name))
                {
                    string? value = GetStringByColumnName(cursor, name);
                    if (!string.IsNullOrEmpty(value))
                        Debug.WriteLine(name + " = '" + value + "'");
                }
            }
            else
            {
                Debug.WriteLine("Cursor has no columns.");
            }
#endif

            if (mimeType == ContactsContract.CommonDataKinds.StructuredName.ContentItemType)
            {
                firstName ??= GetStringByColumnName(cursor, ContactsContract.CommonDataKinds.StructuredName.GivenName);
                middleName ??= GetStringByColumnName(cursor, ContactsContract.CommonDataKinds.StructuredName.MiddleName);
                lastName ??= GetStringByColumnName(cursor, ContactsContract.CommonDataKinds.StructuredName.FamilyName);

                if (string.IsNullOrWhiteSpace(firstName)
                    && string.IsNullOrWhiteSpace(middleName)
                    && string.IsNullOrWhiteSpace(lastName))
                {
                    var name = GetStringByColumnName(cursor, ContactsContract.Data.InterfaceConsts.Data1);
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        (firstName, middleName, lastName) = SplitDisplayName(name);
                    }
                }

                continue;
            }

            if (mimeType == ContactsContract.CommonDataKinds.Nickname.ContentItemType)
            {
                nickname ??= GetStringByColumnName(cursor, ContactsContract.CommonDataKinds.Nickname.Name)
                    ?? GetStringByColumnName(cursor, ContactsContract.Data.InterfaceConsts.Data1);
                continue;
            }

            if (mimeType == ContactsContract.CommonDataKinds.Email.ContentItemType)
            {
                var address = GetStringByColumnName(cursor, ContactsContract.CommonDataKinds.Email.Address)
                    ?? GetStringByColumnName(cursor, ContactsContract.Data.InterfaceConsts.Data1);

                if (!string.IsNullOrWhiteSpace(address))
                {
                    var emailType = GetEmailTypeLabel(cursor);
                    emailAddresses.Add($"{emailType}: {address}");
                }
            }
        } while (cursor.MoveToNext());

        if (string.IsNullOrWhiteSpace(firstName)
            && string.IsNullOrWhiteSpace(middleName)
            && string.IsNullOrWhiteSpace(lastName)
            && !string.IsNullOrWhiteSpace(displayName))
        {
            (firstName, middleName, lastName) = SplitDisplayName(displayName);
        }

        return new SelectedContactDetails(
            EmailAddress: emailAddresses.Count > 0 ? string.Join(" | ", emailAddresses) : null,
            FirstName: firstName,
            MiddleName: middleName,
            Nickname: nickname,
            LastName: lastName);
    }

    private static (string? FirstName, string? MiddleName, string? LastName) SplitDisplayName(string displayName)
    {
        var parts = displayName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return (null, null, null);
        }

        if (parts.Length == 1)
        {
            return (parts[0], null, null);
        }

        if (parts.Length == 2)
        {
            return (parts[0], null, parts[1]);
        }

        var firstName = parts[0];
        var lastName = parts[^1];
        var middleName = string.Join(' ', parts[1..^1]);
        return (firstName, middleName, lastName);
    }

    private static string? GetStringByColumnName(global::Android.Database.ICursor cursor, string columnName)
    {
        var columnIndex = cursor.GetColumnIndex(columnName);
        return columnIndex >= 0 ? cursor.GetString(columnIndex) : null;
    }

    private static string GetEmailTypeLabel(global::Android.Database.ICursor cursor)
    {
        const int EmailTypeCustom = 0;
        const int EmailTypeHome = 1;
        const int EmailTypeWork = 2;
        const int EmailTypeOther = 3;
        const int EmailTypeMobile = 4;

        var typeIndex = cursor.GetColumnIndex(
            ContactsContract.CommonDataKinds.Email.InterfaceConsts.Type);

        var type = typeIndex >= 0 && !cursor.IsNull(typeIndex)
            ? cursor.GetInt(typeIndex)
            : EmailTypeOther;

        var customLabel = GetStringByColumnName(
            cursor,
            ContactsContract.CommonDataKinds.Email.InterfaceConsts.Label);

        return type switch
        {
            EmailTypeHome => "Home",
            EmailTypeWork => "Work",
            EmailTypeMobile => "Mobile",
            EmailTypeCustom => string.IsNullOrWhiteSpace(customLabel) ? "Custom" : customLabel,
            EmailTypeOther => "Other",
            _ => "Other"
        };
    }
    public sealed record SelectedContactDetails(
        string? EmailAddress,
        string? FirstName,
        string? MiddleName,
        string? Nickname,
        string? LastName);
}
