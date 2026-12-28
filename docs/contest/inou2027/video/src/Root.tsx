import React from "react";
import { Composition } from "remotion";
import { Promo } from "./Promo";
import { TOTAL_FRAMES } from "./timeline";
import "./fonts";

export const RemotionRoot: React.FC = () => (
  <Composition id="Promo" component={Promo} durationInFrames={TOTAL_FRAMES} fps={30} width={1920} height={1080} />
);
