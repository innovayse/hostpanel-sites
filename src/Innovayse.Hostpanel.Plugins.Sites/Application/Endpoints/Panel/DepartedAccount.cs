namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>
/// What was known of the last connected AI account when it was disconnected, so that connecting another one does not
/// silently leave behind credits clients paid for.
/// </summary>
/// <param name="Prefix">The owner reference prefix of the account, which tells one organization from another: the AI
/// service gives an organization its earlier prefix back, and never gives it to another.</param>
/// <param name="OrganizationName">The organization.</param>
/// <param name="SoldUnspent">The credits its clients had not used, or null when it could not be read.</param>
internal sealed record DepartedAccount(string Prefix, string OrganizationName, decimal? SoldUnspent);
