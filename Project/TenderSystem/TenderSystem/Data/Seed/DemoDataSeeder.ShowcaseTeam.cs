namespace TenderSystem.Data.Seed;

public static partial class DemoDataSeeder
{
    /// <summary>
    /// THE DEFAULT PEOPLE of the showcase story: the project team itself, one account per seat, so every teammate signs in with their own e-mail.
    /// (This is the only file with their addresses. To use other people without touching the code, put App_Data/showcase-accounts.csv: it wins over this list.)
    /// The names say the seat: "EV #1" is the first committee seat (the Department Manager), "EV #4" is the member who still has a step left,
    /// "TopComm #1" casts the last Top Committee vote. The departments follow the team's own choice; the first committee person works in the
    /// department of the requester (IT), because the Department Manager of a tender comes from the requesting department.
    /// </summary>
    public static ShowcaseCast DefaultShowcaseCast { get; } = new(
        Requesters: [new("danaqusai7@gmail.com", "Dana Dep #1", "IT", "Galaxy Chief")],
        Officer: new("nadaalawneh504@gmail.com", "Nada SF", "Quality Control", "Shawerma Chief"),
        Manager: new("danakhateeb2003@gmail.com", "Dana SM", "Research & Development", "Broasted Chief"),
        Committee:
        [
            new("abdallahaltamimi42@gmail.com", "Abdallah EV #1", "IT", "Pizza Chief"),
            new("sawalmehsara885@gmail.com", "sara EV #2", "Production", "Burger Chief"),
            new("deyaaaalwardat@gmail.com", "Deyaa EV #3", "Sourcing", "Pan Cake Chief"),
            new("albadarnehmarwa@gmail.com", "Marwa EV #4", "IT", "Chees Cake Chief"),
        ],
        Top:
        [
            new("wadeayawanseh@gmail.com", "Wadea TopComm #1", "Packaging", "Spagatey Chief"),
            new("wadiebelal@gmail.com", "Wadea TopComm #2", "IT", "Oreo Chief"),
            new("abdullahaltamimi300@gmail.com", "Abdallah TopComm #3", "Quality Control", "Twix Chief"),
            new("diyaaalwardat259@gmail.com", "Deyaa TopComm #4", "Research & Development", "Snickers Chief"),
        ],
        // the first three supplier companies: Petra Glass Works, Amman Pack Solutions, Jordan Valley Closures
        SupplierEmails: ["sarasawalmeh30@gmail.com", "ddd876666@gmail.com", "deyaawd@gmail.com"]);
}
