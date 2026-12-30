import { authenticatedFetch } from "./authSession";
import type { CopilotAnswer } from "../types/copilot";

export async function askCopilot(question: string, signal?: AbortSignal): Promise<CopilotAnswer> {
  const response = await authenticatedFetch("/api/copilot/ask", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ question }),
    signal,
  });
  if (!response.ok) {
    throw new Error(response.status === 400 ? "Enter a supported question of up to 300 characters." :
      response.status === 403 ? "Your account cannot access this assistant." :
      `Unable to obtain an answer (${response.status}). Try again.`);
  }
  return response.json() as Promise<CopilotAnswer>;
}
