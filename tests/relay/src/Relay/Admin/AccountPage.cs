using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Relay.Admin;

// A second AccountPage in another folder: its OnGet would get the same entry point id as the first one.
public class AccountPage : PageModel
{
    public void OnGet() { }
}
