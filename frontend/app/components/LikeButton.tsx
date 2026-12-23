"use client";

import { useState } from "react";

export default function LikeButton() {
  const [likes, setLikes] = useState(0);

  return (
    <div className="mt-8 text-center">
      <p className="mb-4 text-lg">Likes: {likes}</p>

      <button
        onClick={() => setLikes((current) => current + 2)}
        className="rounded-lg bg-violet-600 px-6 py-3 text-white"
      >
        Like this project
      </button>
       <button
        onClick={() => setLikes((current) => current = 0)}
        className="rounded-lg bg-violet-600 px-6 py-3 text-white"
      >
        reset
      </button>
    </div>
  );
}