namespace Shalimar.Crm;

/// <summary>Fictional, deterministic demo data. Every call returns an independent snapshot.</summary>
public static class SeedData
{
    public static DateOnly Today { get; } = new(2026, 6, 18);

    public static CrmSnapshot CreateSnapshot()
    {
        TeamMember[] members =
        [
            new(SeedId(1, 1), "Alex Morgan", "AM", MemberColor.Emerald),
            new(SeedId(1, 2), "Priya Shah", "PS", MemberColor.Blue),
            new(SeedId(1, 3), "Jordan Lee", "JL", MemberColor.Amber),
            new(SeedId(1, 4), "Sam Rivera", "SR", MemberColor.Rose)
        ];
        Company[] companies =
        [
            new(SeedId(2, 1), "Northstar Labs", "Technology", new Uri("https://northstarlabs.example"), "Austin, TX", SeedId(1, 1), 86, 12400000m),
            new(SeedId(2, 2), "Bloom & Co", "Retail", new Uri("https://bloomandco.example"), "Portland, OR", SeedId(1, 2), 42, 6800000m),
            new(SeedId(2, 3), "Meridian Health", "Healthcare", new Uri("https://meridianhealth.example"), "Boston, MA", SeedId(1, 3), 240, 38200000m),
            new(SeedId(2, 4), "Forma Architecture", "Design", new Uri("https://forma.example"), "Chicago, IL", SeedId(1, 1), 31, 4600000m),
            new(SeedId(2, 5), "Harbor Logistics", "Logistics", new Uri("https://harborlogistics.example"), "Seattle, WA", SeedId(1, 4), 175, 27900000m),
            new(SeedId(2, 6), "Solstice Energy", "Energy", new Uri("https://solsticeenergy.example"), "Denver, CO", SeedId(1, 2), 112, 18600000m),
            new(SeedId(2, 7), "Common Ground", "Hospitality", new Uri("https://commonground.example"), "Brooklyn, NY", SeedId(1, 3), 58, 8100000m),
            new(SeedId(2, 8), "Papertrail Studio", "Creative services", new Uri("https://papertrail.example"), "Los Angeles, CA", SeedId(1, 4), 19, 2300000m)
        ];
        Contact[] contacts =
        [
            Person(1, "Maya Chen", "maya", "Head of Product", 1, ContactStatus.Customer, 1, new DateOnly(2026, 6, 17), "Prefers a short written agenda before meetings. Exploring a second product team rollout.", ["Champion", "Expansion"]),
            Person(2, "Elliot Brooks", "elliot", "CTO", 1, ContactStatus.Qualified, 1, new DateOnly(2026, 6, 12), "Technical sponsor. Security review scheduled for the next procurement cycle.", ["Decision maker"]),
            Person(3, "Olivia Bennett", "olivia", "Founder", 2, ContactStatus.Customer, 2, new DateOnly(2026, 6, 16), "Preparing the autumn collection launch; needs a consistent story across stores.", ["VIP", "Retail"]),
            Person(4, "Noah Patel", "noah", "Marketing Director", 2, ContactStatus.Qualified, 2, new DateOnly(2026, 6, 10), "Requested examples of campaign measurement dashboards.", ["Marketing"]),
            Person(5, "Amara Okafor", "amara", "VP of Operations", 3, ContactStatus.Qualified, 3, new DateOnly(2026, 6, 18), "Coordinating stakeholders across three regional clinics.", ["Enterprise", "Decision maker"]),
            Person(6, "Lucas Reed", "lucas", "IT Director", 3, ContactStatus.Lead, 3, new DateOnly(2026, 6, 5), "Interested in accessible patient communications. Send an implementation outline.", ["Technical"]),
            Person(7, "Sofia Martinez", "sofia", "Managing Partner", 4, ContactStatus.Customer, 1, new DateOnly(2026, 6, 15), "Portfolio refresh delivered. Discussing a new residential practice website.", ["Design", "Champion"]),
            Person(8, "Theo Williams", "theo", "Studio Manager", 4, ContactStatus.Lead, 1, new DateOnly(2026, 6, 8), "Collecting project photography for the next case study.", ["Content"]),
            Person(9, "Isabella Kim", "isabella", "Commercial Director", 5, ContactStatus.Qualified, 4, new DateOnly(2026, 6, 17), "Proposal needs separate rollout milestones for each distribution center.", ["Enterprise"]),
            Person(10, "Daniel Torres", "daniel", "Operations Lead", 5, ContactStatus.Customer, 4, new DateOnly(2026, 6, 11), "Pilot dashboard helped identify handoff delays. Wants a broader rollout.", ["Champion", "Expansion"]),
            Person(11, "Zoe Anderson", "zoe", "Chief Marketing Officer", 6, ContactStatus.Qualified, 2, new DateOnly(2026, 6, 13), "Board presentation in July. Position renewable services for commercial customers.", ["Decision maker", "Marketing"]),
            Person(12, "Arjun Mehta", "arjun", "Partnerships Manager", 6, ContactStatus.Lead, 2, new DateOnly(2026, 6, 4), "Met at a clean energy roundtable. Follow up with partner portal examples.", ["Partnerships"]),
            Person(13, "Grace Wilson", "grace", "Co-founder", 7, ContactStatus.Customer, 3, new DateOnly(2026, 6, 16), "Opening a second location. Keep the launch package simple and reusable.", ["VIP"]),
            Person(14, "Leo Davis", "leo", "Guest Experience Lead", 7, ContactStatus.Qualified, 3, new DateOnly(2026, 6, 9), "Wants fewer steps in group booking and a clearer event inquiry form.", ["Customer experience"]),
            Person(15, "Freya Thompson", "freya", "Creative Director", 8, ContactStatus.Customer, 4, new DateOnly(2026, 6, 14), "Potential collaboration on editorial systems for a shared client.", ["Partner", "Design"]),
            Person(16, "Owen Clark", "owen", "Producer", 8, ContactStatus.Inactive, 4, new DateOnly(2026, 5, 20), "Project postponed until the next fiscal year. No immediate outreach needed.", ["On hold"]),
            Person(17, "Aisha Rahman", "aisha", "Customer Success Lead", 1, ContactStatus.Lead, 1, new DateOnly(2026, 6, 7), "Gathering feedback from the first onboarding cohort.", ["Expansion"]),
            Person(18, "Henry Scott", "henry", "Finance Manager", 2, ContactStatus.Inactive, 2, new DateOnly(2026, 5, 26), "Previous seasonal campaign closed. Retain for future budgeting conversations.", ["Finance"]),
            Person(19, "Chloe Nguyen", "chloe", "Procurement Manager", 3, ContactStatus.Qualified, 3, new DateOnly(2026, 6, 12), "Needs a clear statement of work and invoice schedule before approval.", ["Procurement"]),
            Person(20, "Mateo Garcia", "mateo", "Regional Manager", 5, ContactStatus.Lead, 4, new DateOnly(2026, 6, 6), "Evaluating a local pilot before committing the west coast region.", ["West coast"])
        ];
        Deal[] deals =
        [
            Opportunity(1, "Northstar customer portal", 1, 1, DealStage.Won, 1, new DateOnly(2026, 3, 20), 42000, 100, "Phase one delivered; customer team trained."),
            Opportunity(2, "Bloom spring campaign", 2, 3, DealStage.Won, 2, new DateOnly(2026, 4, 15), 18500, 100, "Campaign toolkit approved and published."),
            Opportunity(3, "Forma portfolio refresh", 4, 7, DealStage.Won, 1, new DateOnly(2026, 5, 12), 24000, 100, "New portfolio launched with six case studies."),
            Opportunity(4, "Common Ground launch kit", 7, 13, DealStage.Won, 3, new DateOnly(2026, 6, 8), 12800, 100, "Opening week assets delivered."),
            Opportunity(5, "Harbor operations dashboard", 5, 10, DealStage.Won, 4, new DateOnly(2026, 6, 14), 36000, 100, "Pilot sign-off received."),
            Opportunity(6, "Northstar team expansion", 1, 2, DealStage.Negotiation, 1, new DateOnly(2026, 6, 28), 58000, 85, "Final security review and commercial terms."),
            Opportunity(7, "Bloom autumn collection", 2, 4, DealStage.Proposal, 2, new DateOnly(2026, 7, 12), 27500, 60, "Three creative directions presented."),
            Opportunity(8, "Meridian patient experience", 3, 5, DealStage.Negotiation, 3, new DateOnly(2026, 6, 30), 92000, 80, "Procurement reviewing the statement of work."),
            Opportunity(9, "Forma residential practice", 4, 7, DealStage.Qualified, 1, new DateOnly(2026, 7, 22), 32000, 40, "Scope workshop complete."),
            Opportunity(10, "Harbor regional rollout", 5, 9, DealStage.Proposal, 4, new DateOnly(2026, 7, 8), 67000, 65, "Phased rollout proposal sent."),
            Opportunity(11, "Solstice brand platform", 6, 11, DealStage.Proposal, 2, new DateOnly(2026, 7, 18), 48000, 55, "Brand positioning and commercial audience research."),
            Opportunity(12, "Solstice partner portal", 6, 12, DealStage.Lead, 2, new DateOnly(2026, 8, 14), 39000, 20, "Discovery call awaiting confirmation."),
            Opportunity(13, "Common Ground bookings", 7, 14, DealStage.Qualified, 3, new DateOnly(2026, 7, 25), 21500, 45, "Guest journey mapping in progress."),
            Opportunity(14, "Papertrail editorial system", 8, 15, DealStage.Qualified, 4, new DateOnly(2026, 8, 5), 26000, 40, "Joint design sprint being scoped."),
            Opportunity(15, "Meridian clinic onboarding", 3, 6, DealStage.Lead, 3, new DateOnly(2026, 8, 20), 54000, 15, "Early requirements gathering."),
            Opportunity(16, "Northstar learning center", 1, 17, DealStage.Lead, 1, new DateOnly(2026, 8, 10), 17500, 25, "Customer education discovery."),
            Opportunity(17, "Papertrail production retainer", 8, 16, DealStage.Lost, 4, new DateOnly(2026, 5, 22), 14400, 0, "Client deferred its production budget."),
            Opportunity(18, "Bloom loyalty pilot", 2, 18, DealStage.Lost, 2, new DateOnly(2026, 4, 28), 22000, 0, "Internal team selected for the pilot."),
            Opportunity(19, "Harbor west coast pilot", 5, 20, DealStage.Qualified, 4, new DateOnly(2026, 8, 1), 29500, 35, "Regional stakeholder meeting scheduled."),
            Opportunity(20, "Meridian accessibility audit", 3, 19, DealStage.Negotiation, 3, new DateOnly(2026, 6, 25), 16500, 90, "Purchase order expected this week.")
        ];
        CrmTask[] tasks =
        [
            Task(1, "Send revised Northstar agreement", TaskKind.Email, TaskPriority.High, new DateOnly(2026, 6, 18), 2, 1),
            Task(2, "Review Meridian procurement feedback", TaskKind.Meeting, TaskPriority.High, new DateOnly(2026, 6, 18), 19, 3),
            Task(3, "Follow up on Harbor proposal", TaskKind.Call, TaskPriority.High, new DateOnly(2026, 6, 17), 9, 4),
            Task(4, "Share Bloom campaign references", TaskKind.Email, TaskPriority.Medium, new DateOnly(2026, 6, 19), 4, 2),
            Task(5, "Book Solstice discovery session", TaskKind.Call, TaskPriority.Medium, new DateOnly(2026, 6, 20), 12, 2),
            Task(6, "Collect Forma project photography", TaskKind.FollowUp, TaskPriority.Low, new DateOnly(2026, 6, 22), 8, 1),
            Task(7, "Prepare Common Ground booking workshop", TaskKind.Meeting, TaskPriority.Medium, new DateOnly(2026, 6, 19), 14, 3),
            Task(8, "Confirm Papertrail sprint dates", TaskKind.Email, TaskPriority.Medium, new DateOnly(2026, 6, 23), 15, 4),
            Task(9, "Share Northstar onboarding survey", TaskKind.FollowUp, TaskPriority.Low, new DateOnly(2026, 6, 24), 17, 1),
            Task(10, "Send Meridian accessibility scope", TaskKind.Email, TaskPriority.High, new DateOnly(2026, 6, 16), 5, 3, true),
            Task(11, "Celebrate Harbor pilot sign-off", TaskKind.Call, TaskPriority.Low, new DateOnly(2026, 6, 15), 10, 4, true),
            Task(12, "Check in after Bloom launch", TaskKind.Call, TaskPriority.Medium, new DateOnly(2026, 6, 16), 3, 2, true),
            Task(13, "Draft west coast pilot outline", TaskKind.FollowUp, TaskPriority.Medium, new DateOnly(2026, 6, 25), 20, 4),
            Task(14, "Schedule Northstar quarterly review", TaskKind.Meeting, TaskPriority.High, new DateOnly(2026, 6, 17), 1, 1)
        ];
        Activity[] activities =
        [
            Event(1, ActivityKind.Meeting, "Meridian review completed", "Amara aligned the regional teams on next steps.", new DateOnly(2026, 6, 18), 5, 3, 3),
            Event(2, ActivityKind.Email, "Agreement sent to Northstar", "Updated milestones and support terms shared with Elliot.", new DateOnly(2026, 6, 18), 2, 1, 1),
            Event(3, ActivityKind.Call, "Harbor rollout discussion", "Isabella requested a phased distribution-center rollout.", new DateOnly(2026, 6, 17), 9, 5, 4),
            Event(4, ActivityKind.Note, "Northstar expansion signal", "Maya introduced a second product team to the portal.", new DateOnly(2026, 6, 17), 1, 1, 1),
            Event(5, ActivityKind.Email, "Bloom creative brief received", "Olivia shared autumn collection dates and audience priorities.", new DateOnly(2026, 6, 16), 3, 2, 2),
            Event(6, ActivityKind.Meeting, "Second location discovery", "Grace outlined Common Ground's opening plans.", new DateOnly(2026, 6, 16), 13, 7, 3),
            Event(7, ActivityKind.Note, "Forma website feedback", "Sofia approved the final portfolio case-study layout.", new DateOnly(2026, 6, 15), 7, 4, 1),
            Event(8, ActivityKind.Deal, "Harbor dashboard won", "$36,000 pilot signed off by operations.", new DateOnly(2026, 6, 14), 10, 5, 4),
            Event(9, ActivityKind.Meeting, "Papertrail collaboration scoped", "Freya proposed an editorial system design sprint.", new DateOnly(2026, 6, 14), 15, 8, 4),
            Event(10, ActivityKind.Call, "Solstice positioning review", "Zoe clarified the commercial customer focus.", new DateOnly(2026, 6, 13), 11, 6, 2),
            Event(11, ActivityKind.Email, "Procurement checklist received", "Chloe shared approval requirements and invoice dates.", new DateOnly(2026, 6, 12), 19, 3, 3),
            Event(12, ActivityKind.Deal, "Common Ground launch delivered", "Opening assets and the reusable launch kit were approved.", new DateOnly(2026, 6, 8), 13, 7, 3)
        ];
        return new(contacts, companies, deals, tasks, activities, members, Today, CrmOptions.Create());
    }

    private static Guid SeedId(int family, int id) => new(family, 0, 0, 0, 0, 0, 0, 0, 0, (byte)(id >> 8), (byte)id);

    private static Contact Person(int id, string name, string email, string role, int company, ContactStatus status, int owner, DateOnly date, string notes, string[] tags) =>
        new(SeedId(3, id), name, $"{email}@company{company}.example", $"+1 202-555-{100 + id:0000}", role, SeedId(2, company), status, SeedId(1, owner), date, notes, tags);
    private static Deal Opportunity(int id, string name, int company, int contact, DealStage stage, int owner, DateOnly date, decimal value, int probability, string notes) =>
        new(SeedId(4, id), name, SeedId(2, company), SeedId(3, contact), stage, SeedId(1, owner), date, notes, value, probability);
    private static CrmTask Task(int id, string title, TaskKind type, TaskPriority priority, DateOnly date, int contact, int owner, bool completed = false) =>
        new(SeedId(5, id), title, type, priority, date, SeedId(3, contact), SeedId(1, owner), completed);
    private static Activity Event(int id, ActivityKind kind, string title, string detail, DateOnly date, int contact, int company, int owner) =>
        new(SeedId(6, id), kind, title, detail, date, SeedId(3, contact), SeedId(2, company), SeedId(1, owner));
}
