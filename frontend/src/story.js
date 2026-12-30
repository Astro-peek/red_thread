// Presentation-only mappings. All case content comes from the backend API.
const portraits = { suspect_001: "anaya.png", suspect_002: "kabir.png", suspect_003: "nisha.png" };
const clueIcons = ["♞", "◷", "♫", "☕", "▣", "◉", "▤", "▧", "✉", "〰"];
// What the suspect is shown doing while their reply is on its way, in turn.
const thinkingMoods = {
  suspect_001: ["thinking", "pausing, listening closely", "choosing her words carefully"],
  suspect_002: ["thinking", "frowning impatiently", "getting angry"],
  suspect_003: ["thinking", "studying you for a moment", "weighing her answer"],
  suspect_004: ["thinking", "straightening a file", "checking the time"],
  suspect_005: ["thinking", "pouring tea", "glancing towards the children"],
  suspect_006: ["thinking", "rubbing his eyes", "looking at you a little too long"],
  suspect_007: ["listening", "folding his hands", "letting the silence sit"],
};
const defaultQuestions = [
  "What was your relationship with the victim?",
  "Where were you on the night of the murder?",
  "Is there anything you have not told the investigators?",
];
const suggestedQuestions = {
  suspect_004: [
    "Who do you think killed Rishabh?",
    "Who has seen the case files?",
    "What do you have against me?",
  ],
  suspect_005: [
    "Why did Rishabh come here?",
    "What did Anaya do at Lantern House?",
    "Who pays for this house?",
  ],
  suspect_006: [
    "How well did you know Rishabh?",
    "Should I be on this case?",
    "What happened the night my family was attacked?",
  ],
  suspect_007: [
    "Do you think I am fit for this case?",
    "Why is my memory getting worse?",
    "What do you make of the man I am looking for?",
  ],
};

// Stands in for a portrait that has not been drawn yet: a silhouette with the person's initials.
function placeholderPortrait(name) {
  const words = name.replace(/^(Dr\.|Chief|Inspector)\s+/, "").split(/\s+/);
  const initials = words.map((word) => word.match(/[A-Z]/)?.[0] || "").join("").slice(0, 2);
  return "data:image/svg+xml," + encodeURIComponent(
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 480"><rect width="400" height="480" fill="#22282b"/>` +
    `<g fill="#3b4448"><circle cx="200" cy="185" r="82"/><path d="M45 480c0-115 70-175 155-175s155 60 155 175z"/></g>` +
    `<text x="200" y="207" fill="#e4dcd3" font-family="Georgia,serif" font-size="64" text-anchor="middle">${initials}</text></svg>`
  );
}

export function presentSuspect(suspect) {
  // Adapts one item returned by GET /sessions/{session_id}/suspects to the existing
  // component field names. Portraits/icons are presentation assets, not case data.
  const portrait = portraits[suspect.suspect_id];
  return {
    id: suspect.suspect_id,
    name: suspect.name,
    role: [suspect.occupation, suspect.relationship_to_victim].filter(Boolean).join(" · "),
    portrait: portrait ? import.meta.env.BASE_URL + portrait : placeholderPortrait(suspect.name),
    intro: suspect.public_description,
    suspected: suspect.suspected,
    available: suspect.available,
    interviewOpen: suspect.interview_open,
    unavailableNote: suspect.unavailable_note || "",
    thinking: thinkingMoods[suspect.suspect_id] || ["thinking", "considering the question", "hesitating"],
    questions: suggestedQuestions[suspect.suspect_id] || defaultQuestions,
  };
}

export function presentClue(clue, index = 0) {
  // Adapts clue summaries/details returned by GET /sessions/{id}/evidence.
  return {
    id: clue.clue_id,
    name: clue.title,
    type: clue.clue_type.replaceAll("_", " "),
    icon: clueIcons[index % clueIcons.length],
    summary: clue.source,
    detail: clue.description || clue.source,
  };
}

export const initialProgress = { notes: "", links: [], theory: null };
