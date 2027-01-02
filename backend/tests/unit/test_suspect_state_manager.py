import json
from dataclasses import replace
from pathlib import Path

import pytest

from shared.contracts.errors import (
    ContractValidationError,
    PermissionDeniedError,
    ResourceNotFoundError,
    StateConflictError,
)
from shared.contracts.suspect_state import SuspectState
from src.case_engine import CaseEngine
from src.game_state import GameStateManager, InMemoryGameStateRepository
from src.progression import ProgressionManager


def create_manager(case_001_engine, case_001_progression):
    repository = InMemoryGameStateRepository()
    manager = GameStateManager(
        case_001_engine,
        repository,
        case_001_progression,
    )
    return manager


def test_add_suspect_clue_requires_global_discovery(
    case_001_engine, case_001_progression
):
    manager = create_manager(case_001_engine, case_001_progression)
    state = manager.create_game_session(game_id="game-1")

    with pytest.raises(PermissionDeniedError):
        manager.add_suspect_clue(
            "game-1", "suspect_001", "clue_001", state.revision
        )

    discovered = manager.discover_clue(
        "game-1", "clue_001", state.revision
    )

    result = manager.add_suspect_clue(
        "game-1",
        "suspect_001",
        "clue_001",
        discovered.state.revision,
    )

    assert result.changed is True
    assert result.state.suspect_states[0].discovered_clue_ids == (
        "clue_001",
    )


def test_add_suspect_clue_rejects_unknown_clue(
    case_001_engine, case_001_progression
):
    manager = create_manager(case_001_engine, case_001_progression)
    state = manager.create_game_session(game_id="game-2")

    with pytest.raises(ResourceNotFoundError):
        manager.add_suspect_clue(
            "game-2", "suspect_001", "clue_999", state.revision
        )


def test_reveal_suspect_fact_rejects_unknown_fact(
    case_001_engine, case_001_progression
):
    manager = create_manager(case_001_engine, case_001_progression)
    state = manager.create_game_session(game_id="game-3")

    with pytest.raises(ResourceNotFoundError):
        manager.reveal_suspect_fact(
            "game-3", "suspect_001", "fact_999", state.revision
        )


def test_reveal_suspect_fact_rejects_unauthorized_fact():
    case_data_root = Path(__file__).resolve().parents[2] / "case_data"
    engine = CaseEngine.load("case_001", case_data_root)
    progression = ProgressionManager.from_engine(engine, case_data_root)

    manager = GameStateManager(
        engine,
        InMemoryGameStateRepository(),
        progression,
    )

    state = manager.create_game_session(game_id="game-10")

    with pytest.raises(PermissionDeniedError):
        manager.reveal_suspect_fact(
            "game-10",
            "suspect_001",
            "fact_051",
            state.revision,
        )


def test_reveal_suspect_fact_rejects_unmet_suspect():
    case_data_root = Path(__file__).resolve().parents[2] / "case_data"
    engine = CaseEngine.load("case_001", case_data_root)
    progression = ProgressionManager.from_engine(engine, case_data_root)

    manager = GameStateManager(
        engine,
        InMemoryGameStateRepository(),
        progression,
    )

    state = manager.create_game_session(game_id="game-11")

    with pytest.raises(ResourceNotFoundError):
        manager.reveal_suspect_fact(
            "game-11",
            "suspect_005",
            "fact_006",
            state.revision,
        )


def test_suspect_progress_is_preserved(
    case_001_engine, case_001_progression
):
    manager = create_manager(case_001_engine, case_001_progression)
    state = manager.create_game_session(game_id="game-4")

    discovered = manager.discover_clue(
        "game-4", "clue_001", state.revision
    )

    added = manager.add_suspect_clue(
        "game-4",
        "suspect_001",
        "clue_001",
        discovered.state.revision,
    )

    revealed = manager.reveal_suspect_fact(
        "game-4",
        "suspect_001",
        "fact_001",
        added.state.revision,
    )

    interrogated = manager.increment_interrogation_count(
        "game-4",
        "suspect_001",
        revealed.state.revision,
    )

    suspect_state = interrogated.state.suspect_states[0]

    assert suspect_state.discovered_clue_ids == ("clue_001",)
    assert suspect_state.revealed_fact_ids == ("fact_001",)
    assert suspect_state.interrogation_count == 1


def test_suspect_states_are_session_specific(
    case_001_engine, case_001_progression
):
    manager = create_manager(case_001_engine, case_001_progression)

    first = manager.create_game_session(game_id="game-5")
    manager.create_game_session(game_id="game-6")

    manager.increment_interrogation_count(
        "game-5", "suspect_001", first.revision
    )

    assert len(manager.get_game_state("game-5").suspect_states) == 1
    assert manager.get_game_state("game-6").suspect_states == ()


def test_interrogation_update_rejects_stale_revision(
    case_001_engine, case_001_progression
):
    manager = create_manager(case_001_engine, case_001_progression)
    state = manager.create_game_session(game_id="game-7")

    manager.increment_interrogation_count(
        "game-7", "suspect_001", state.revision
    )

    with pytest.raises(StateConflictError):
        manager.increment_interrogation_count(
            "game-7", "suspect_001", state.revision
        )


def test_interrogation_update_requires_revision(
    case_001_engine, case_001_progression
):
    manager = create_manager(case_001_engine, case_001_progression)
    manager.create_game_session(game_id="game-8")

    with pytest.raises(TypeError):
        manager.increment_interrogation_count(
            "game-8", "suspect_001"
        )


def test_interrogation_rejects_unmet_suspect():
    case_data_root = Path(__file__).resolve().parents[2] / "case_data"
    engine = CaseEngine.load("case_001", case_data_root)
    progression = ProgressionManager.from_engine(engine, case_data_root)

    manager = GameStateManager(
        engine,
        InMemoryGameStateRepository(),
        progression,
    )

    state = manager.create_game_session(game_id="game-9")

    with pytest.raises(ResourceNotFoundError):
        manager.increment_interrogation_count(
            "game-9", "suspect_005", state.revision
        )


@pytest.mark.parametrize(
    "field",
    ["discovered_clue_ids", "revealed_fact_ids"],
)
def test_from_dict_rejects_string_id_collections(field):
    with pytest.raises(TypeError):
        SuspectState.from_dict({
            "suspect_id": "suspect_001",
            field: "clue",
        })


def test_suspect_state_json_round_trip():
    original = SuspectState(
        suspect_id="suspect_001",
        discovered_clue_ids=("clue_001",),
        revealed_fact_ids=("fact_001",),
        interrogation_count=2,
    )

    serialized = json.dumps(original.to_dict())
    restored = SuspectState.from_dict(json.loads(serialized))

    assert restored == original


def test_suspect_state_does_not_store_availability_or_reaction_markers():
    assert "is_available" not in SuspectState.__dataclass_fields__
    assert "reaction_marker_ids" not in SuspectState.__dataclass_fields__


@pytest.mark.parametrize(
    "suspect_state",
    [
        SuspectState(suspect_id="suspect_999"),
        SuspectState(
            suspect_id="suspect_001",
            discovered_clue_ids=("clue_999",),
        ),
        SuspectState(
            suspect_id="suspect_001",
            revealed_fact_ids=("fact_999",),
        ),
        SuspectState(
            suspect_id="suspect_001",
            discovered_clue_ids=("clue_001",),
        ),
    ],
)
def test_authorization_rejects_invalid_suspect_state(
    initial_game_state,
    case_001_progression,
    suspect_state,
):
    state = replace(
        initial_game_state,
        suspect_states=(suspect_state,),
    )

    with pytest.raises(ContractValidationError):
        case_001_progression.authorization.validate_state(state)
