import Image, { type ImageProps } from "next/image";

type DemoImageProps = Omit<ImageProps, "src" | "onError" | "unoptimized"> & { src: string };

/** Local demo assets; retain the native Next image sizing and loading behavior. */
export default function DemoImage({ src, alt, ...props }: DemoImageProps) {
  return <Image {...props} alt={alt} src={src} unoptimized={src.startsWith("https://") || src.endsWith(".svg")} />;
}
