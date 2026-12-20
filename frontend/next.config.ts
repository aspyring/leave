import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // The runtime image copies the standalone Node server and its traced dependencies rather than the entire
  // build tree.
  output: "standalone",
};

export default nextConfig;
