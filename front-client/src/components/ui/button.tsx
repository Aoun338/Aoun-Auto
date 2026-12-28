import * as React from "react";
import { Slot } from "@radix-ui/react-slot";
import { cva, type VariantProps } from "class-variance-authority";
import { cn } from "@/lib/utils";

const variantes = cva(
  "inline-flex items-center justify-center gap-2 rounded-2xl font-semibold transition-[transform,background-color,opacity] active:scale-[.98] disabled:pointer-events-none disabled:opacity-45 cursor-pointer select-none",
  {
    variants: {
      variant: {
        principal: "bg-rouge text-sur-rouge hover:bg-rouge-fonce",
        contour: "border-[1.5px] border-ligne-2 text-creme hover:bg-carte",
        clair: "bg-creme text-[#141517] hover:bg-white",
        fantome: "text-rouge-clair hover:bg-carte",
      },
      size: {
        grand: "h-14 px-6 text-base",
        moyen: "h-12 px-5 text-[15px]",
        icone: "size-11 rounded-[14px]",
      },
    },
    defaultVariants: { variant: "principal", size: "grand" },
  },
);

export interface ButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement>, VariantProps<typeof variantes> {
  asChild?: boolean;
}

export const Button = React.forwardRef<HTMLButtonElement, ButtonProps>(
  ({ className, variant, size, asChild = false, ...props }, ref) => {
    const Comp = asChild ? Slot : "button";
    return <Comp className={cn(variantes({ variant, size, className }))} ref={ref} {...props} />;
  },
);
Button.displayName = "Button";
