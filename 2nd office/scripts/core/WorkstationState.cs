using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Shared CIB investigation data store and workstation UI/navigation state autoload (RT-023-08 & RT-023-12).
/// Mocked from backend/case_data/case_001/*.json and aligned to backend/api/schemas/responses.py
/// so Chavi (RT-023-10), Anand (RT-023-09), and future HTTP API wiring can consume a single source.
/// </summary>
public partial class WorkstationState : Node
{
    [Signal]
    public delegate void DataChangedEventHandler();

    [Signal]
    public delegate void StatePersistedEventHandler();

    public sealed class CaseInfo
    {
        public string CaseId { get; set; } = "";
        public string BackendCaseId { get; set; } = "";
        public string Title { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public string Status { get; set; } = "ACTIVE";
        public int StageIndex { get; set; } = 3;
        public int TotalStages { get; set; } = 5;
        public string StageTitle { get; set; } = "";
        public string StageDescription { get; set; } = "";
        public string Victim { get; set; } = "";
        public string CrimeScene { get; set; } = "";
        public string LeadInvestigator { get; set; } = "";
        public string TimeWindow { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public sealed class SuspectEntry
    {
        public string SuspectId { get; set; } = "";
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public string Occupation { get; set; } = "";
        public string RelationshipToVictim { get; set; } = "";
        public string PublicDescription { get; set; } = "";
        public bool Interviewed { get; set; }
        public string PortraitPath { get; set; } = "";
    }

    public sealed class ClueEntry
    {
        public string ClueId { get; set; } = "";
        public string Title { get; set; } = "";
        public string ClueType { get; set; } = "";
        public string Source { get; set; } = "";
        public string Description { get; set; } = "";
        public string DiscoveredAt { get; set; } = "";
        public bool Collected { get; set; }
    }

    public sealed class LeadEntry
    {
        public string LeadId { get; set; } = "";
        public string Title { get; set; } = "";
        public string Priority { get; set; } = "MEDIUM";
        public string Status { get; set; } = "PENDING";
        public string PreviousStatus { get; set; } = "PENDING";
        public string Category { get; set; } = "";
        public string Detail { get; set; } = "";
        public string RelatedTarget { get; set; } = "";
        public bool Completed { get; set; }
    }

    public sealed class TimelineEventEntry
    {
        public string EventId { get; set; } = "";
        public string TimeText { get; set; } = "";
        public string Certainty { get; set; } = "UNDETERMINED";
        public string Description { get; set; } = "";
        public string InvolvedLabels { get; set; } = "";
    }

    public sealed class LocationEntry
    {
        public string LocationId { get; set; } = "";
        public string RoomCode { get; set; } = "";
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public bool Unlocked { get; set; }
        public bool IsCurrent { get; set; }
        public string Description { get; set; } = "";
        public string UnlockRequirement { get; set; } = "";
        public string ScenePath { get; set; } = "";
    }

    // Active Case Data
    public CaseInfo ActiveCase { get; private set; } = new();
    public List<SuspectEntry> Suspects { get; } = new();
    public List<ClueEntry> Clues { get; } = new();
    public List<LeadEntry> Leads { get; } = new();
    public List<TimelineEventEntry> TimelineEvents { get; } = new();
    public List<LocationEntry> Locations { get; } = new();

    // UI & Navigation State Persistence (RT-023-12)
    public int ActiveTabIndex { get; set; } = 0;
    public int EvidenceSubTab { get; set; } = 0; // 0 = Archive, 1 = Timeline
    public string SelectedSuspectId { get; set; } = "suspect_001";
    public string SelectedClueId { get; set; } = "clue_001";
    public string SelectedLeadId { get; set; } = "lead_01";
    public string SelectedLocationId { get; set; } = "loc_interrogation";
    public bool WorkstationMinimized { get; set; } = false;
    public bool CibAppOpen { get; set; } = false;
    public bool CibAppMinimized { get; set; } = false;
    public bool RecycleBinOpen { get; set; } = false;
    public string LastRoomScenePath { get; set; } = "res://scenes/detective_department.tscn";
    public string LastSpawnId { get; set; } = "from_corridor";

    private readonly Dictionary<string, bool> _roomFlags = new();

    public const string DefaultLeadSavePath = "user://leads_state.json";

    private sealed class LeadSaveEntry
    {
        [JsonPropertyName("lead_id")] public string LeadId { get; set; } = "";
        [JsonPropertyName("status")] public string Status { get; set; } = "";
        [JsonPropertyName("previous_status")] public string PreviousStatus { get; set; }
        [JsonPropertyName("completed")] public bool Completed { get; set; }
    }

    public override void _Ready()
    {
        SeedMockCase001();
        LoadLeadStates();
    }

    public void SeedMockCase001()
    {
        ActiveCase = new CaseInfo
        {
            CaseId = "CIB-001",
            BackendCaseId = "case_001",
            Title = "The Silent Witness",
            Subtitle = "Blackwood Residency Homicide  ·  The Puppeteer File",
            Status = "ACTIVE",
            StageIndex = 3,
            TotalStages = 5,
            StageTitle = "Suspect Evidence",
            StageDescription = "Every suspect has been interviewed and the forensic picture is in place. Evidence tied to individual suspects becomes obtainable.",
            Victim = "Dr. Rishabh Malhotra (Clinical Psychologist)",
            CrimeScene = "Blackwood Residency, 17th Floor Study",
            LeadInvestigator = "Det. Aarav Mehra",
            TimeWindow = "72 Hours (Note #03)",
            Description = "Dr. Rishabh Malhotra, a clinical psychologist and behavioural analyst, is found dead in his 17th-floor apartment at Blackwood Residency. He sits upright in his study facing an empty chair, a half-finished chess game between them, and a handwritten note on the table is addressed to Detective Aarav Mehra in a hand he knows all too well. Three people were close to Rishabh, and each is keeping something hidden. Aarav has 72 hours to find out who met Rishabh that evening, and why a man he barely knew held a secret about the night Aarav's family died."
        };

        Suspects.Clear();
        Suspects.AddRange(new[]
        {
            new SuspectEntry
            {
                SuspectId = "suspect_001",
                Name = "Anaya Kapoor",
                Age = 29,
                Occupation = "Musician",
                RelationshipToVictim = "Acquaintance (claims last met 2 weeks ago)",
                PublicDescription = "A composed young woman who moves through unfamiliar spaces with confidence and listens closely to everyone around her. She says she can recognise people by their footsteps.",
                Interviewed = true,
                PortraitPath = "res://assets/ui/workstation/suspect_anaya.png"
            },
            new SuspectEntry
            {
                SuspectId = "suspect_002",
                Name = "Kabir Malhotra",
                Age = 36,
                Occupation = "Entrepreneur",
                RelationshipToVictim = "Younger brother of Rishabh Malhotra",
                PublicDescription = "A sharply dressed, restless businessman who is quick to bristle when the conversation turns to money or family. He says he was at a business dinner during the murder.",
                Interviewed = true,
                PortraitPath = "res://assets/ui/workstation/suspect_kabir.png"
            },
            new SuspectEntry
            {
                SuspectId = "suspect_003",
                Name = "Dr. Nisha Verma",
                Age = 34,
                Occupation = "Psychiatrist",
                RelationshipToVictim = "Research colleague of Rishabh Malhotra",
                PublicDescription = "A poised, precise professional who watches people as carefully as she speaks to them. She says Rishabh seemed afraid of someone but never told her who.",
                Interviewed = false,
                PortraitPath = "res://assets/ui/workstation/suspect_nisha.png"
            }
        });

        Clues.Clear();
        Clues.AddRange(new[]
        {
            // 12 Collected Clues (clue_001 .. clue_012)
            new ClueEntry { ClueId = "clue_001", Title = "The Chessboard", ClueType = "physical_evidence", Source = "Victim's study, between the two chairs", DiscoveredAt = "Day 1 · 09:15", Collected = true, Description = "A chessboard sits between two chairs in the study. There are 15 pieces on the board instead of 16: the black king is missing, and the victim's right hand holds a white piece. The position suggests the victim was playing someone who understood advanced chess." },
            new ClueEntry { ClueId = "clue_002", Title = "The Broken Watch", ClueType = "physical_evidence", Source = "Victim's wristwatch", DiscoveredAt = "Day 1 · 09:22", Collected = true, Description = "Rishabh's wristwatch has stopped at 9:17 PM. The watch is damaged internally, so the stopped hands cannot be treated as the time of death." },
            new ClueEntry { ClueId = "clue_003", Title = "The Audio Recording", ClueType = "digital_evidence", Source = "Victim's phone", DiscoveredAt = "Day 1 · 11:05", Collected = true, Description = "A 17-second audio recording recovered from the victim's phone captures two people talking, followed by a clock chiming three times. The speakers have not been identified." },
            new ClueEntry { ClueId = "clue_004", Title = "The Coffee Cups", ClueType = "forensic_evidence", Source = "Crime scene and forensic analysis", DiscoveredAt = "Day 1 · 09:30", Collected = true, Description = "Two cups of coffee were found at the scene. Lab tests found traces of poison in one cup; the other is clean. Only one of the cups carries the victim's fingerprints." },
            new ClueEntry { ClueId = "clue_005", Title = "The Elevator Footage", ClueType = "digital_evidence", Source = "Blackwood Residency security cameras", DiscoveredAt = "Day 1 · 11:40", Collected = true, Description = "Building cameras show three people entering the apartment floor that evening. One person's face is never captured." },
            new ClueEntry { ClueId = "clue_006", Title = "The Blind Woman's Statement", ClueType = "witness_statement", Source = "Interview with Anaya Kapoor", DiscoveredAt = "Day 1 · 13:20", Collected = true, Description = "Anaya says she heard the victim arguing with someone at 9:40 PM. She says she recognised the other person's footsteps as belonging to someone she knows, but has not said who." },
            new ClueEntry { ClueId = "clue_007", Title = "The Missing Research File", ClueType = "digital_evidence", Source = "Victim's computer access logs", DiscoveredAt = "Day 1 · 12:15", Collected = true, Description = "A confidential document titled Project Echo is missing from the victim's computer. Access logs show it was last opened about three hours before his death. It is not known whether the file was removed, copied or destroyed." },
            new ClueEntry { ClueId = "clue_008", Title = "The Photograph", ClueType = "physical_evidence", Source = "Inside the victim's desk", DiscoveredAt = "Day 1 · 14:00", Collected = true, Description = "A photograph hidden inside the victim's desk shows Rishabh, Anaya, Dr. Nisha Verma and a man no one has identified, standing together. It was taken seven years ago." },
            new ClueEntry { ClueId = "clue_009", Title = "The Unsent Message", ClueType = "digital_evidence", Source = "Victim's message drafts", DiscoveredAt = "Day 1 · 14:18", Collected = true, Description = "A message in the victim's drafts reads: \"I know what happened to Tara. He wasn't alone that night.\" It was never sent." },
            new ClueEntry { ClueId = "clue_010", Title = "The Red Thread", ClueType = "forensic_evidence", Source = "Forensic examination of the victim", DiscoveredAt = "Day 1 · 15:02", Collected = true, Description = "A small red thread was found beneath the victim's fingernail. It does not match his own clothing or the visible clothing of the three suspects." },
            new ClueEntry { ClueId = "clue_011", Title = "The Medical Examiner's Findings", ClueType = "forensic_evidence", Source = "Medical examiner's report", DiscoveredAt = "Day 1 · 15:45", Collected = true, Description = "The medical examiner concludes that Rishabh Malhotra died of poisoning and estimates that death occurred between 9:00 PM and 10:30 PM. This is an estimate, not a confirmed time." },
            new ClueEntry { ClueId = "clue_012", Title = "The Killer's Note", ClueType = "document", Source = "Table in the victim's study", DiscoveredAt = "Day 1 · 09:10", Collected = true, Description = "A handwritten note lies on the table, addressed to \"Detective\": \"you always believed that understanding people meant knowing what they would do next. Let's see if you understand what happened yesterday.\" Below it is the handwritten number 03. Aarav recognises the handwriting as that of the killer who murdered his family." },

            // 5 Available / Pending Collection Clues
            new ClueEntry { ClueId = "clue_014", Title = "Fingerprints on the Chessboard", ClueType = "forensic_evidence", Source = "Fingerprint analysis of the chessboard", DiscoveredAt = "Pending Lab Release", Collected = false, Description = "Fingerprints recovered from the chessboard are matched to Kabir Malhotra. The prints alone do not show when they were left." },
            new ClueEntry { ClueId = "clue_015", Title = "The Large Transfer", ClueType = "financial_record", Source = "Financial records", DiscoveredAt = "Pending Subpoena", Collected = false, Description = "Financial records show that Kabir recently transferred a large sum of money to an account that has not been identified." },
            new ClueEntry { ClueId = "clue_019", Title = "Anaya's Knowledge of the Apartment", ClueType = "circumstantial_evidence", Source = "Follow-up interview with Anaya Kapoor", DiscoveredAt = "Pending Verification", Collected = false, Description = "Anaya describes details of the layout of Rishabh's apartment, even though she says she has never been there. How she learned the layout is unknown." },
            new ClueEntry { ClueId = "clue_020", Title = "Nisha's Evening Visit", ClueType = "circumstantial_evidence", Source = "Evening visit to the victim's apartment", DiscoveredAt = "Pending Interview", Collected = false, Description = "Dr. Nisha Verma was at Rishabh's apartment on the evening he died. The purpose and length of her visit have not been established." },
            new ClueEntry { ClueId = "clue_021", Title = "Access to Restricted Medications", ClueType = "document", Source = "Records of restricted medication access", DiscoveredAt = "Pending Lab Release", Collected = false, Description = "Records show that Dr. Nisha Verma has access to restricted medications. Nothing yet links this access to the poison used." }
        });

        Leads.Clear();
        Leads.AddRange(new[]
        {
            // 5 Pending / Active Leads
            new LeadEntry { LeadId = "lead_01", Title = "Verify Kabir's fingerprints on the chessboard", Priority = "HIGH", Status = "IN PROGRESS", Category = "Forensics", RelatedTarget = "Kabir Malhotra · R-102", Completed = false, Detail = "Cross-check latent prints pulled from the study chessboard (clue_014) against Kabir Malhotra's recorded access history and his conflicting business-dinner alibi." },
            new LeadEntry { LeadId = "lead_02", Title = "Trace the missing Project Echo research file", Priority = "HIGH", Status = "PENDING", Category = "Digital", RelatedTarget = "Dr. Nisha Verma · Study PC", Completed = false, Detail = "Access logs show Project Echo was last opened about three hours before death. Determine whether the document was copied, deleted, or removed by a visitor." },
            new LeadEntry { LeadId = "lead_03", Title = "Identify the unidentified man in the 7-year-old photo", Priority = "MEDIUM", Status = "PENDING", Category = "Archive", RelatedTarget = "clue_008 · Evidence Vault", Completed = false, Detail = "The desk photograph shows Rishabh, Anaya, Dr. Nisha Verma, and an unknown fourth man. Request archival records to confirm his identity." },
            new LeadEntry { LeadId = "lead_04", Title = "Question Anaya on footsteps heard at 9:40 PM", Priority = "HIGH", Status = "PENDING", Category = "Interrogation", RelatedTarget = "Anaya Kapoor · R-301", Completed = false, Detail = "Anaya claims she recognised the footsteps of the person arguing with Rishabh at 9:40 PM, but refused to name them. Press her in Interrogation Room R-301." },
            new LeadEntry { LeadId = "lead_05", Title = "Complete interview with Dr. Nisha Verma", Priority = "HIGH", Status = "PENDING", Category = "Interrogation", RelatedTarget = "Dr. Nisha Verma · R-301", Completed = false, Detail = "Verify the purpose and duration of Nisha's evening visit, her access to restricted medications, and how she learned non-public details about Aarav's family." },

            // 4 Completed Objectives
            new LeadEntry { LeadId = "obj_01", Title = "Examine the study chessboard and coffee cups", Priority = "HIGH", Status = "COMPLETED", Category = "Crime Scene", RelatedTarget = "Blackwood Residency · Apt 17B", Completed = true, Detail = "Catalogued 15 pieces (missing black king) and confirmed poison traces in one of the two study coffee cups." },
            new LeadEntry { LeadId = "obj_02", Title = "Log handwritten note #03 from The Puppeteer", Priority = "HIGH", Status = "COMPLETED", Category = "Evidence", RelatedTarget = "clue_012 · Study Desk", Completed = true, Detail = "Documented handwriting match connecting the study note to the perpetrator of Aarav Mehra's family murder 18 months ago." },
            new LeadEntry { LeadId = "obj_03", Title = "Pull Blackwood Residency elevator footage", Priority = "MEDIUM", Status = "COMPLETED", Category = "Digital", RelatedTarget = "clue_005 · Security Feed", Completed = true, Detail = "Recovered corridor camera feed showing three individuals entering the 17th floor that evening, with one face obscured." },
            new LeadEntry { LeadId = "obj_04", Title = "Obtain Medical Examiner's preliminary report", Priority = "MEDIUM", Status = "COMPLETED", Category = "Forensics", RelatedTarget = "clue_011 · R-102", Completed = true, Detail = "Confirmed cause of death as poisoning with an estimated window between 9:00 PM and 10:30 PM on Day 1." }
        });

        TimelineEvents.Clear();
        TimelineEvents.AddRange(new[]
        {
            new TimelineEventEntry { EventId = "event_001", TimeText = "Approx. 10 yrs before Day 1", Certainty = "APPROXIMATE", Description = "Anaya Kapoor loses her eyesight at the age of 19 following an accident.", InvolvedLabels = "Anaya Kapoor" },
            new TimelineEventEntry { EventId = "event_002", TimeText = "Approx. 7 yrs before Day 1", Certainty = "APPROXIMATE", Description = "A photograph is taken showing Rishabh Malhotra, Anaya Kapoor, Dr. Nisha Verma and an unidentified man standing together.", InvolvedLabels = "Rishabh, Anaya, Nisha, Unidentified Man" },
            new TimelineEventEntry { EventId = "event_003", TimeText = "Approx. 18 mos & 3 days prior", Certainty = "APPROXIMATE", Description = "Aarav Mehra publicly humiliates the Puppeteer by predicting his next move. The Puppeteer disappears after promising to take away everything that makes Aarav human.", InvolvedLabels = "Det. Aarav Mehra, The Puppeteer" },
            new TimelineEventEntry { EventId = "event_004", TimeText = "Approx. 18 mos before Day 1", Certainty = "APPROXIMATE", Description = "Three days after the confrontation, Aarav finds his wife Lavanya and daughter Tara murdered. The Puppeteer is never caught.", InvolvedLabels = "Aarav, Lavanya, Tara, The Puppeteer" },
            new TimelineEventEntry { EventId = "event_005", TimeText = "Approx. 6 mos before Day 1", Certainty = "APPROXIMATE", Description = "Anaya Kapoor begins receiving anonymous letters.", InvolvedLabels = "Anaya Kapoor" },
            new TimelineEventEntry { EventId = "event_006", TimeText = "Years prior (start unknown)", Certainty = "UNDETERMINED", Description = "The psychological experiment connecting Aarav's family murder to the current murders begins. Its start date and relative order are not established.", InvolvedLabels = "Det. Aarav Mehra, The Puppeteer" },
            new TimelineEventEntry { EventId = "event_007", TimeText = "Before Rishabh's death", Certainty = "UNDETERMINED", Description = "Rishabh writes an unsent message in his drafts: \"I know what happened to Tara. He wasn't alone that night.\"", InvolvedLabels = "Dr. Rishabh Malhotra, Tara Mehra" },
            new TimelineEventEntry { EventId = "event_008", TimeText = "Day 1 · ~3 hrs before death", Certainty = "APPROXIMATE", Description = "The Project Echo document on Rishabh's computer is accessed for the last time.", InvolvedLabels = "Dr. Rishabh Malhotra" },
            new TimelineEventEntry { EventId = "event_009", TimeText = "Day 1 · Evening", Certainty = "UNDETERMINED", Description = "Dr. Nisha Verma visits Rishabh at his apartment. The purpose and duration of the visit are not established.", InvolvedLabels = "Dr. Nisha Verma, Dr. Rishabh Malhotra" },
            new TimelineEventEntry { EventId = "event_010", TimeText = "Day 1 · Evening", Certainty = "UNDETERMINED", Description = "Three people enter the apartment floor, as recorded by building cameras. One person's face is not captured. Their identities are not established.", InvolvedLabels = "Unidentified Visitors (3)" },
            new TimelineEventEntry { EventId = "event_011", TimeText = "Day 1 · 9:00 PM – 10:30 PM", Certainty = "ESTIMATED", Description = "Rishabh Malhotra dies of poisoning in his study. One of two coffee cups at the scene contains traces of the poison.", InvolvedLabels = "Dr. Rishabh Malhotra, The Puppeteer" },
            new TimelineEventEntry { EventId = "event_012", TimeText = "Day 1 · 9:17 PM displayed", Certainty = "UNVERIFIED", Description = "Rishabh's damaged wristwatch stops at 9:17 PM. The actual time it stopped is not established.", InvolvedLabels = "Dr. Rishabh Malhotra" },
            new TimelineEventEntry { EventId = "event_013", TimeText = "Day 1 · After death", Certainty = "UNDETERMINED", Description = "Rishabh is found seated in his study facing an empty chair, with a chessboard between the chairs, a white piece in his right hand, the black king missing, two coffee cups present, and a note with the number 03 on the table.", InvolvedLabels = "Dr. Rishabh Malhotra, Det. Aarav Mehra" },
            new TimelineEventEntry { EventId = "event_014", TimeText = "Day 1 · After discovery", Certainty = "UNDETERMINED", Description = "Aarav recognises the handwriting on the note as that of the killer who murdered his family.", InvolvedLabels = "Det. Aarav Mehra, The Puppeteer" },
            new TimelineEventEntry { EventId = "event_015", TimeText = "Day 1 · Delivery unknown", Certainty = "UNDETERMINED", Description = "The Puppeteer's message to Aarav is delivered: three people, three days, three mistakes.", InvolvedLabels = "The Puppeteer, Det. Aarav Mehra" }
        });

        Locations.Clear();
        Locations.AddRange(new[]
        {
            new LocationEntry { LocationId = "loc_detectives", RoomCode = "R-103", Name = "Detective Department", Category = "CIB HQ · Active", Unlocked = true, IsCurrent = true, Description = "Main detective bullpen and Chief's workstation terminal. Central hub for reviewing case data, leads, and cross-checking bureau records.", UnlockRequirement = "Cleared — Active assignment", ScenePath = "res://scenes/detective_department.tscn" },
            new LocationEntry { LocationId = "loc_director", RoomCode = "R-104", Name = "Director's Office", Category = "CIB HQ · Command", Unlocked = true, IsCurrent = false, Description = "Executive office overseeing the Puppeteer investigation, fitness review memos, and secured bureau correspondence.", UnlockRequirement = "Cleared — Senior clearance", ScenePath = "res://scenes/director_office.tscn" },
            new LocationEntry { LocationId = "loc_forensics", RoomCode = "R-102", Name = "Forensics Laboratory", Category = "CIB HQ · Science", Unlocked = true, IsCurrent = false, Description = "Toxicology, fingerprint analysis, and physical trace examination lab handling coffee cup residue, red thread fiber, and chessboard prints.", UnlockRequirement = "Cleared — Lab access granted", ScenePath = "res://scenes/forensics_lab.tscn" },
            new LocationEntry { LocationId = "loc_interrogation", RoomCode = "R-301", Name = "Interrogation Room", Category = "CIB HQ · Detention", Unlocked = true, IsCurrent = false, Description = "Monitored questioning suite connected to Observation Room R-302 via one-way glass. Primary location for suspect interviews.", UnlockRequirement = "Cleared — Suspect questioning authorized", ScenePath = "res://scenes/interrogation_room.tscn" },
            new LocationEntry { LocationId = "loc_evidence", RoomCode = "R-101", Name = "Evidence Archive Vault", Category = "CIB HQ · Restricted", Unlocked = true, IsCurrent = false, Description = "Secure storage room for sealed case boxes, physical artifacts, and historical archive files from prior Puppeteer incidents.", UnlockRequirement = "Cleared — Evidence access granted", ScenePath = "res://scenes/evidence_room.tscn" },
            new LocationEntry { LocationId = "loc_briefing", RoomCode = "R-201", Name = "Briefing Room", Category = "CIB HQ · Restricted", Unlocked = true, IsCurrent = false, Description = "Command briefing suite for multi-department reviews, press statements, and final accusation sign-off.", UnlockRequirement = "Cleared — Briefing access granted", ScenePath = "res://scenes/briefing_room.tscn" },
            new LocationEntry { LocationId = "loc_crime_scene", RoomCode = "EXT-01", Name = "Blackwood Residency (Apt 17B)", Category = "Field Location", Unlocked = false, IsCurrent = false, Description = "17th-floor study of Dr. Rishabh Malhotra. Sealed under municipal warrant pending Stage 4 follow-up reconstruction.", UnlockRequirement = "Locked — Complete Stage 3 Suspect Evidence review", ScenePath = "" }
        });
    }

    public int GetCollectedClueCount() => Clues.Count(c => c.Collected);
    public int GetAvailableClueCount() => Clues.Count(c => !c.Collected);
    public int GetPendingLeadCount() => Leads.Count(l => !l.Completed);
    public int GetCompletedLeadCount() => Leads.Count(l => l.Completed);
    public int GetUnlockedLocationCount() => Locations.Count(l => l.Unlocked);
    public int GetLockedLocationCount() => Locations.Count(l => !l.Unlocked);
    public int GetInterviewedSuspectCount() => Suspects.Count(s => s.Interviewed);

    public int GetProgressPercent()
    {
        // With 12/17 clues, 4/9 leads, 2/3 interviewed, base stage 3 -> 62% initially.
        int totalClues = Math.Max(1, Clues.Count);
        int totalLeads = Math.Max(1, Leads.Count);
        int totalSuspects = Math.Max(1, Suspects.Count);
        double clueRatio = (double)GetCollectedClueCount() / totalClues;
        double leadRatio = (double)GetCompletedLeadCount() / totalLeads;
        double interviewRatio = (double)GetInterviewedSuspectCount() / totalSuspects;
        double score = clueRatio * 0.42 + leadRatio * 0.44 + interviewRatio * 0.14;
        return Mathf.Clamp(Mathf.RoundToInt((float)(score * 100.0)), 0, 100);
    }

    public void ToggleLeadCompleted(string leadId)
    {
        var lead = Leads.FirstOrDefault(l => l.LeadId == leadId);
        if (lead == null)
            return;
        if (!lead.Completed)
        {
            lead.PreviousStatus = NormalizePendingStatus(lead.Status);
            lead.Completed = true;
            lead.Status = "COMPLETED";
        }
        else
        {
            lead.Completed = false;
            lead.Status = NormalizePendingStatus(lead.PreviousStatus);
        }
        SaveLeadStates();
        EmitSignal(SignalName.DataChanged);
    }

    public void SaveLeadStates(string path = DefaultLeadSavePath)
    {
        var payload = Leads.Select(l => new LeadSaveEntry
        {
            LeadId = l.LeadId,
            Status = l.Status,
            PreviousStatus = NormalizePendingStatus(l.PreviousStatus),
            Completed = l.Completed
        }).ToList();

        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (file == null)
        {
            GD.PushWarning($"WorkstationState: Failed to save leads to '{path}' ({FileAccess.GetOpenError()})");
            return;
        }
        file.StoreString(JsonSerializer.Serialize(payload));
        EmitSignal(SignalName.StatePersisted);
    }

    public void LoadLeadStates(string path = DefaultLeadSavePath)
    {
        if (!FileAccess.FileExists(path))
            return;

        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file == null)
        {
            GD.PushWarning($"WorkstationState: Failed to load leads from '{path}' ({FileAccess.GetOpenError()})");
            return;
        }

        List<LeadSaveEntry> saved;
        try
        {
            saved = JsonSerializer.Deserialize<List<LeadSaveEntry>>(file.GetAsText());
        }
        catch (JsonException ex)
        {
            GD.PushWarning($"WorkstationState: Invalid lead save JSON in '{path}': {ex.Message}");
            return;
        }

        if (saved == null)
            return;

        foreach (var entry in saved)
        {
            var lead = Leads.FirstOrDefault(l => l.LeadId == entry.LeadId);
            if (lead == null)
                continue;
            lead.Completed = entry.Completed;
            lead.PreviousStatus = NormalizePendingStatus(entry.PreviousStatus);
            lead.Status = entry.Completed
                ? "COMPLETED"
                : (string.IsNullOrWhiteSpace(entry.Status) || entry.Status == "COMPLETED"
                    ? lead.PreviousStatus
                    : entry.Status);
        }
    }

    private static string NormalizePendingStatus(string status)
        => string.IsNullOrWhiteSpace(status) || status == "COMPLETED" ? "PENDING" : status;

    public SuspectEntry GetSuspect(string suspectId)
        => Suspects.FirstOrDefault(s => s.SuspectId == suspectId) ?? Suspects.FirstOrDefault();

    public ClueEntry GetClue(string clueId)
        => Clues.FirstOrDefault(c => c.ClueId == clueId) ?? Clues.FirstOrDefault();

    public LeadEntry GetLead(string leadId)
        => Leads.FirstOrDefault(l => l.LeadId == leadId) ?? Leads.FirstOrDefault();

    public LocationEntry GetLocation(string locId)
        => Locations.FirstOrDefault(l => l.LocationId == locId) ?? Locations.FirstOrDefault();

    public void SetRoomFlag(string key, bool value)
    {
        _roomFlags[key] = value;
        EmitSignal(SignalName.StatePersisted);
    }

    public bool GetRoomFlag(string key, bool defaultValue = false)
        => _roomFlags.TryGetValue(key, out bool val) ? val : defaultValue;

    public void RecordRoomLocation(string scenePath, string spawnId)
    {
        LastRoomScenePath = scenePath;
        LastSpawnId = spawnId;
        EmitSignal(SignalName.StatePersisted);
    }
}
