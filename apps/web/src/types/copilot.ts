export interface CopilotEvidence {
  label: string;
  value: string;
  detail: string;
  source: string;
  route: string;
  observedAtUtc: string | null;
}

export interface CopilotAnswer {
  intent: string;
  answer: string;
  answeredAtUtc: string;
  evidence: CopilotEvidence[];
  followUps: string[];
}
