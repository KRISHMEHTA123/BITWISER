import type { TerminateGroupResult, TerminateResult } from "../types/metrics";

export async function terminateSingleProcess(
  pid: number,
  expectedName: string,
  force = false
): Promise<TerminateResult> {
  const resp = await fetch(`/api/processes/${pid}/terminate`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({
      expected_name: expectedName,
      force,
      confirm: true,
    }),
  });
  if (!resp.ok) {
    throw new Error(`Failed to close process (${resp.status})`);
  }
  return (await resp.json()) as TerminateResult;
}

export async function terminateAppGroup(
  appGroup: string,
  targets: Array<{ pid: number; name: string }>,
  force = false
): Promise<TerminateGroupResult> {
  const resp = await fetch("/api/processes/terminate-group", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({
      app_group: appGroup,
      targets,
      force,
      confirm: true,
    }),
  });
  if (!resp.ok) {
    throw new Error(`Failed to close ${appGroup} (${resp.status})`);
  }
  return (await resp.json()) as TerminateGroupResult;
}
