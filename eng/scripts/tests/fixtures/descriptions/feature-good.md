## Problem

An operator cannot see why a message was dead-lettered.

## Proposal

Show the error code next to every dead-lettered message.

## Acceptance criteria

Given a message that failed with a permanent error
When the operator lists the dead letters
Then the entry shows the error code
