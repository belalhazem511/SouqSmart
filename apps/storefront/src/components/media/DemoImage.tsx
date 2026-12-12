"use client";

import Image, { type ImageProps } from "next/image";
import { useState } from "react";
import { getDemoMedia } from "./demo-media";

type DemoImageProps = Omit<ImageProps, "src" | "onError" | "unoptimized"> & { src: string };

/** Real reference imagery for the demo, with the existing local asset as a resilient fallback. */
export default function DemoImage({ src, alt, ...props }: DemoImageProps) {
  const remote = getDemoMedia(src);
  const [failedSource, setFailedSource] = useState<string | null>(null);
  const resolved = failedSource === remote ? src : remote;

  return (
    <Image
      {...props}
      alt={alt}
      src={resolved}
      unoptimized={resolved.startsWith("https://") || resolved.endsWith(".svg")}
      referrerPolicy="no-referrer"
      onError={() => { if (resolved !== src) setFailedSource(remote); }}
    />
  );
}
