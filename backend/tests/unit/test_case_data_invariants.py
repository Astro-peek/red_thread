"""Sprint 1 / A1-A2: check that all CASE_001 files agree."""

import pytest
from pathlib import Path
from src.progression.knowledge import load_npc_knowledge
from src.case_engine import CaseEngine
from src.case_engine.validation import validate_case_data

pytestmark = pytest.mark.sprint1


def test_case_json_lists_match_loaded_records(case_001_engine):
    # Read the IDs listed in case.json.
    case = case_001_engine.case

    # Read the IDs returned by the CaseEngine.
    loaded_suspect_ids = []
    for suspect in case_001_engine.list_suspects():
        loaded_suspect_ids.append(suspect.suspect_id)

    loaded_fact_ids = []
    for fact in case_001_engine.list_facts():
        loaded_fact_ids.append(fact.fact_id)

    loaded_clue_ids = []
    for clue in case_001_engine.list_clues():
        loaded_clue_ids.append(clue.clue_id)

    loaded_event_ids = []
    for event in case_001_engine.list_timeline_events():
        loaded_event_ids.append(event.timeline_event_id)

    # Verify: every list must match what case.json declares.
    assert tuple(loaded_suspect_ids) == case.suspect_ids
    assert tuple(loaded_fact_ids) == case.fact_ids
    assert tuple(loaded_clue_ids) == case.clue_ids
    assert tuple(loaded_event_ids) == case.timeline_event_ids


def test_ids_are_not_repeated_inside_case_lists(case_001_engine):
    # Check each group of records separately.
    all_id_lists = []

    suspect_ids = []
    for suspect in case_001_engine.list_suspects():
        suspect_ids.append(suspect.suspect_id)
    all_id_lists.append(suspect_ids)

    fact_ids = []
    for fact in case_001_engine.list_facts():
        fact_ids.append(fact.fact_id)
    all_id_lists.append(fact_ids)

    clue_ids = []
    for clue in case_001_engine.list_clues():
        clue_ids.append(clue.clue_id)
    all_id_lists.append(clue_ids)

    event_ids = []
    for event in case_001_engine.list_timeline_events():
        event_ids.append(event.timeline_event_id)
    all_id_lists.append(event_ids)

    # A set keeps only unique values. The lengths must therefore be equal.
    for id_list in all_id_lists:
        assert len(id_list) == len(set(id_list))


def test_case_records_use_the_correct_case_id(case_001_engine):
    # All records loaded for this test should belong to case_001.
    expected_case_id = case_001_engine.case_id

    for fact in case_001_engine.list_facts():
        assert fact.case_id == expected_case_id

    for clue in case_001_engine.list_clues():
        assert clue.case_id == expected_case_id

    for event in case_001_engine.list_timeline_events():
        assert event.case_id == expected_case_id


def test_clues_and_timeline_events_only_reference_existing_facts(case_001_engine):
    # First, collect every fact ID that really exists.
    existing_fact_ids = []
    for fact in case_001_engine.list_facts():
        existing_fact_ids.append(fact.fact_id)

    # Every fact linked to a clue must be in the existing fact list.
    for clue in case_001_engine.list_clues():
        for fact_id in clue.related_fact_ids:
            assert fact_id in existing_fact_ids

    # Every fact linked to a timeline event must also exist.
    for event in case_001_engine.list_timeline_events():
        for fact_id in event.related_fact_ids:
            assert fact_id in existing_fact_ids


def test_real_case_passes_the_case_data_validator(case_001_data):
    # Act: run the same validator used by the CaseEngine.
    report = validate_case_data(case_001_data)

    # Verify: the real case has no validation errors.
    assert report.is_valid is True
    assert report.errors == ()


def test_in_scope_suspects_have_complete_personality_profiles():
    case_data_root = Path(__file__).resolve().parents[2] / "case_data"

    engine = CaseEngine.load("case_001", case_data_root)

    expected_profiles = {
        "suspect_001": {
            "name": "Anaya Kapoor",
            "traits": {
                "guarded",
                "perceptive",
                "composed",
                "reluctant to discuss her past",
            },
            "speech_markers": (
                "quiet and exact",
                "deliberate pauses",
                "sound, touch and smell",
                "brief, careful statements",
            ),
        },
        "suspect_002": {
            "name": "Kabir Malhotra",
            "traits": {
                "defensive",
                "sarcastic",
                "business-minded",
                "resentful",
            },
            "speech_markers": (
                "clipped, impatient and sarcastic",
                "business language",
                "answers questions with questions",
                "family or money",
            ),
        },
        "suspect_003": {
            "name": "Dr. Nisha Verma",
            "traits": {
                "analytical",
                "controlled",
                "professionally guarded",
                "precise",
            },
            "speech_markers": (
                "calm, clinical and precise",
                "turns questions back",
                "chooses exact words",
                "rare flashes of dry heat",
            ),
        },
    }

    suspects = {
        suspect.suspect_id: suspect
        for suspect in engine.list_suspects()
    }

    for suspect_id, expected in expected_profiles.items():
        assert suspect_id in suspects

        suspect = suspects[suspect_id]

        assert suspect.name == expected["name"]
        assert set(suspect.personality_traits) == expected["traits"]
        assert suspect.background.strip()
        assert suspect.public_description.strip()

        speech_style = suspect.speech_style.casefold()

        for marker in expected["speech_markers"]:
            assert marker in speech_style, (
                f"{suspect.name}: missing speech behaviour '{marker}'"
            )


def test_in_scope_suspect_knowledge_and_clue_fact_relationships():
    case_data_root = Path(__file__).resolve().parents[2] / "case_data"

    engine = CaseEngine.load("case_001", case_data_root)
    knowledge = load_npc_knowledge(engine, case_data_root)

    in_scope_suspects = {
        "suspect_001",
        "suspect_002",
        "suspect_003",
    }

    existing_fact_ids = {
        fact.fact_id for fact in engine.list_facts()
    }

    existing_clue_ids = {
        clue.clue_id for clue in engine.list_clues()
    }

    for suspect_id in in_scope_suspects:
        entry = knowledge[suspect_id]

        known = set(entry.known_fact_ids)
        unknown = set(entry.unknown_fact_ids)
        secret = set(entry.secret_fact_ids)

        # Knowledge categories must not overlap.
        assert known.isdisjoint(unknown)
        assert known.isdisjoint(secret)
        assert unknown.isdisjoint(secret)

        # Every explicitly classified fact must exist.
        assert known | unknown | secret <= existing_fact_ids

        # Every reaction must reference an existing clue.
        for reaction in entry.evidence_reactions:
            assert reaction.clue_id in existing_clue_ids

            # Do not include later-stage reactions in this sprint.
            if int(reaction.clue_id.split("_")[1]) > 28:
                continue

            related_facts = set(
                engine.get_clue(reaction.clue_id).related_fact_ids
            )

            reaction_facts = (
                set(reaction.reveals_fact_ids)
                | set(reaction.conceals_fact_ids)
            )

            # Reaction facts must exist, even when they are
            # contextual facts rather than direct clue facts.
            assert reaction_facts <= existing_fact_ids
            assert related_facts <= existing_fact_ids