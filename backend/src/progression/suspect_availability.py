"""When a suspect enters the story, becomes a suspect, and can no longer be questioned.

Authored under ``suspect_availability`` in ``progression.json``. A suspect without an entry is
met, suspected and available for the whole game, so cases that do not use this are unchanged.
"""

from __future__ import annotations

from collections.abc import Sequence
from dataclasses import dataclass

from shared.contracts._validation import require_string

__all__ = ["SuspectAvailability", "SuspectStatus", "resolve_status", "availability_from_dict"]

_KEYS: frozenset[str] = frozenset(
    {
        "suspect_id",
        "met_stage_id",
        "suspected_stage_id",
        "interview_stage_id",
        "gone_stage_id",
        "gone_note",
    }
)


@dataclass(frozen=True, slots=True)
class SuspectAvailability:
    """Stage limits of one suspect. ``None`` means "from the start" or "never".

    ``interview_stage_id`` is the first stage at which the interview can be completed. The suspect
    can be questioned before it; use it when finishing the interview moves the story on.
    ``gone_note`` is shown to the player once the suspect is gone.
    """

    suspect_id: str
    met_stage_id: str | None = None
    suspected_stage_id: str | None = None
    gone_stage_id: str | None = None
    gone_note: str = ""
    interview_stage_id: str | None = None

    def __post_init__(self) -> None:
        require_string("suspect_id", self.suspect_id)
        for name in ("met_stage_id", "suspected_stage_id", "interview_stage_id", "gone_stage_id"):
            if getattr(self, name) is not None:
                require_string(name, getattr(self, name))
        if not isinstance(self.gone_note, str):
            raise TypeError(f"'gone_note' must be a str, got {type(self.gone_note).__name__}.")
        if (self.gone_stage_id is None) != (not self.gone_note.strip()):
            raise ValueError("'gone_stage_id' and 'gone_note' must be given together.")


@dataclass(frozen=True, slots=True)
class SuspectStatus:
    """A suspect as the player sees them at the current stage."""

    met: bool = True
    suspected: bool = True
    gone: bool = False
    gone_note: str = ""
    interview_open: bool = True

    @property
    def available(self) -> bool:
        """Whether the suspect can be questioned now."""
        return self.met and not self.gone


def resolve_status(
    entry: SuspectAvailability | None, reached_stage_ids: Sequence[str]
) -> SuspectStatus:
    """Status of a suspect once ``reached_stage_ids`` are unlocked."""
    if entry is None:
        return SuspectStatus()

    def reached(stage_id: str | None) -> bool:
        return stage_id is None or stage_id in reached_stage_ids

    met = reached(entry.met_stage_id)
    gone = entry.gone_stage_id is not None and reached(entry.gone_stage_id)
    return SuspectStatus(
        met=met,
        suspected=met and reached(entry.suspected_stage_id),
        gone=gone,
        gone_note=entry.gone_note if gone else "",
        interview_open=met and not gone and reached(entry.interview_stage_id),
    )


def availability_from_dict(data: object, location: str) -> SuspectAvailability:
    if not isinstance(data, dict):
        raise TypeError(f"{location}: expected an object.")
    unknown = sorted(str(key) for key in data if key not in _KEYS)
    if unknown:
        raise ValueError(f"{location}: unknown field(s): {', '.join(unknown)}.")
    if "suspect_id" not in data:
        raise ValueError(f"{location}: missing field(s): suspect_id.")
    try:
        return SuspectAvailability(**data)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{location}: {exc}") from exc
