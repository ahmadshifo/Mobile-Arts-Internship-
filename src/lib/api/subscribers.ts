import type { Subscriber } from "@/types/subscriber";
import { mockApiUrl } from "./urls";

export async function getSubscribers(
  signal?: AbortSignal,
): Promise<Subscriber[]> {
  const response = await fetch(`${mockApiUrl}/subscribers`, {
    cache: "no-store",
    signal,
  });

  if (!response.ok) {
    throw new Error(`Could not load subscribers (HTTP ${response.status}).`);
  }

  return response.json();
}

export async function getSubscriberById(
  id: number,
  signal?: AbortSignal,
): Promise<Subscriber | null> {
  const response = await fetch(`${mockApiUrl}/subscribers/${id}`, {
    cache: "no-store",
    signal,
  });

  if (response.status === 404) {
    return null;
  }

  if (!response.ok) {
    throw new Error(`Could not load subscriber (HTTP ${response.status}).`);
  }

  return response.json();
}
