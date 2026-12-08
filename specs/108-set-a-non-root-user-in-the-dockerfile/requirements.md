# Requirements

- REQ-1 (ubiquitous): The Tool Library image shall run its main process with a uid that is not 0 when started with plain docker run and no --user.
- REQ-2 (event): When the Tool Library image starts alone without root, the Tool Library image shall answer 200 on its health endpoint.
- REQ-3 (ubiquitous): The Tool Library image shall keep the e2e suite of this repository passing.
