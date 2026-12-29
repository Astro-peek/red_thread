"""The playable case, played from the first card to the accusation through the API."""

from __future__ import annotations

import pytest

from .conftest import API, FakeLLMEngine, complete_interview, discover, err, new_session, ok, talk

ANAYA, KABIR, NISHA, RANA, DCOSTA, RATHORE, DUTT = (f"suspect_00{n}" for n in range(1, 8))

# Reaching stage N + 1: the people to interview, then the clues to collect.
STEPS = {
    1: ((), (1, 3, 4)),
    2: ((ANAYA, KABIR, NISHA), (6, 8, 9)),
    3: ((), (14, 15, 17, 18)),
    4: ((), (20, 21, 23)),
    5: ((), (25, 28)),
    6: ((DCOSTA,), (29, 31, 33)),
    7: ((RANA, DUTT), (34, 35, 36)),
    8: ((RATHORE,), (37, 40, 41)),
}
ESSENTIAL = ["clue_045", "clue_046", "clue_049", "clue_050"]


@pytest.fixture
def engine():
    return FakeLLMEngine()


@pytest.fixture
def live(make_client, engine):
    return make_client(engine, case_data_root=None)


def play_to(client, sid: str, stage: int) -> None:
    for number in range(1, stage):
        interviews, clues = STEPS[number]
        for person in interviews:
            ok(talk(client, sid, person, "Walk me through your evening."))
            ok(complete_interview(client, sid, person))
        for clue in clues:
            ok(discover(client, sid, f"clue_{clue:03d}"))
        assert stage_of(client, sid) == f"stage_{number + 1}"


def stage_of(client, sid: str) -> str:
    return ok(client.get(f"{API}/sessions/{sid}"))["stage"]["stage_id"]


def people(client, sid: str) -> dict[str, dict]:
    found = ok(client.get(f"{API}/sessions/{sid}/suspects"))["suspects"]
    return {person["suspect_id"]: person for person in found}


def accuse(client, sid: str, suspect: str, clues=(), motive="motive_protect_identity"):
    return client.post(f"{API}/sessions/{sid}/accuse", json={
        "suspect_id": suspect, "motive_id": motive, "supporting_clue_ids": list(clues),
        "expected_revision": ok(client.get(f"{API}/sessions/{sid}"))["revision"],
    })


def test_the_case_can_be_solved(live):
    sid = new_session(live)
    play_to(live, sid, 9)
    for clue in ESSENTIAL:
        ok(discover(live, sid, clue))
    result = ok(accuse(live, sid, DUTT, ESSENTIAL))
    assert result["verdict"] == "perfect_conviction"
    assert "Tara" in str(result["revealed_facts"])


def test_people_enter_become_suspects_and_die_as_the_story_moves(live):
    sid = new_session(live)
    start = people(live, sid)
    assert DCOSTA not in start and start[DUTT]["suspected"] is False
    err(talk(live, sid, DCOSTA), 404, "NPC_NOT_FOUND")
    err(accuse(live, sid, DCOSTA), 404, "NPC_NOT_FOUND")
    err(accuse(live, sid, DUTT), 403, "NOT_A_SUSPECT")

    play_to(live, sid, 5)
    anaya = people(live, sid)[ANAYA]
    assert anaya["available"] is False and "killed" in anaya["unavailable_note"]
    err(talk(live, sid, ANAYA), 409, "SUSPECT_GONE")


def test_rathore_cannot_die_before_he_is_confronted(live, engine):
    """His interview stays open until stage 8, so finding the last clue cannot skip the scene."""
    sid = new_session(live)
    ok(talk(live, sid, RATHORE, "How are you?"))
    assert people(live, sid)[RATHORE]["interview_open"] is False
    err(complete_interview(live, sid, RATHORE), 409, "INTERVIEW_NOT_OPEN")

    play_to(live, sid, 8)
    for clue in ("clue_037", "clue_040", "clue_041"):
        ok(discover(live, sid, clue))
    assert stage_of(live, sid) == "stage_8"
    engine.prompts.clear()
    ok(talk(live, sid, RATHORE, "Explain this.", presented_clue_ids=["clue_041"]))
    assert "she rang you first, son. four times." in engine.prompts[0].lower()
    ok(complete_interview(live, sid, RATHORE))
    assert stage_of(live, sid) == "stage_9"


def test_the_last_stage_has_the_right_people(live):
    sid = new_session(live)
    play_to(live, sid, 9)
    final = people(live, sid)
    assert len(final) == 7 and all(person["suspected"] for person in final.values())
    assert {i for i, person in final.items() if not person["available"]} == {ANAYA, RATHORE}


def test_prompts_do_not_carry_the_ending_early(live, engine):
    """What the model is never told, it cannot leak."""
    sid = new_session(live)
    play_to(live, sid, 8)
    for person in (KABIR, RANA, DCOSTA, RATHORE, DUTT):
        engine.prompts.clear()
        ok(talk(live, sid, person, "What are you not telling me?"))
        assert engine.prompts
        prompt = " ".join(engine.prompts).lower()
        for secret in ("tara is alive", "tara survived", "neel bhasin", "subject nine", "black king holds"):
            assert secret not in prompt, (person, secret)


def test_the_sketch_reaches_the_culprit_as_a_reaction(live, engine):
    sid = new_session(live)
    play_to(live, sid, 9)
    ok(discover(live, sid, "clue_050"))
    engine.prompts.clear()
    ok(talk(live, sid, DUTT, "Look at this face.", presented_clue_ids=["clue_050"]))
    assert "she had a good eye" in engine.prompts[0].lower()
