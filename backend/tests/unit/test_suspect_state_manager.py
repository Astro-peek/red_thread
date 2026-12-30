import pytest
import json

from src.game_state import GameStateManager, InMemoryGameStateRepository
from shared.contracts.suspect_state import SuspectState
from shared.contracts.errors import StateConflictError


def create_manager(case_001_engine, case_001_progression):
    repository = InMemoryGameStateRepository()
    manager = GameStateManager(
        case_001_engine,
        repository,
        case_001_progression,
    )
    return manager


def test_add_suspect_state(case_001_engine, case_001_progression):
    manager = create_manager(case_001_engine, case_001_progression)
    state = manager.create_game_session(game_id="game-1")

    suspect_state = SuspectState(
        suspect_id="suspect_001",
        discovered_clue_ids=("clue_009",),
    )

    result = manager.update_suspect_state(
        "game-1", suspect_state, state.revision
    )

    assert result.changed is True
    assert result.state.suspect_states == (suspect_state,)
    assert result.state.revision == 1


def test_update_existing_suspect_state(case_001_engine, case_001_progression):
    manager = create_manager(case_001_engine, case_001_progression)
    state = manager.create_game_session(game_id="game-2")

    first = SuspectState(suspect_id="suspect_001")
    result = manager.update_suspect_state("game-2", first, state.revision)

    updated = SuspectState(
        suspect_id="suspect_001",
        discovered_clue_ids=("clue_009",),
    )

    result = manager.update_suspect_state(
        "game-2", updated, result.state.revision
    )

    assert result.changed is True
    assert result.state.suspect_states == (updated,)


def test_suspect_states_are_session_specific(
    case_001_engine, case_001_progression
):
    manager = create_manager(case_001_engine, case_001_progression)

    first = manager.create_game_session(game_id="game-3")
    manager.create_game_session(game_id="game-4")

    suspect_state = SuspectState(suspect_id="suspect_001")

    manager.update_suspect_state("game-3", suspect_state, first.revision)

    assert len(manager.get_game_state("game-3").suspect_states) == 1
    assert manager.get_game_state("game-4").suspect_states == ()


def test_suspect_state_update_rejects_stale_revision(
    case_001_engine, case_001_progression
):
    manager = create_manager(case_001_engine, case_001_progression)
    state = manager.create_game_session(game_id="game-5")

    manager.update_suspect_state(
        "game-5",
        SuspectState(suspect_id="suspect_001"),
        state.revision,
    )

    with pytest.raises(StateConflictError):
        manager.update_suspect_state(
            "game-5",
            SuspectState(suspect_id="suspect_002"),
            state.revision,
        )
def test_suspect_state_json_round_trip():
    original = SuspectState(
        suspect_id="suspect_001",
        discovered_clue_ids=("clue_009",),
        revealed_fact_ids=("fact_014",),
        interrogation_count=2,
        is_available=True,
    )

    serialized = json.dumps(original.to_dict())
    restored = SuspectState.from_dict(json.loads(serialized))

    assert restored == original