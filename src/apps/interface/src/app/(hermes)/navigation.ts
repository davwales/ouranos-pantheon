import { type NavigationBarItem } from "@/components/shared/responsive-navigation-bar/types";

export const HERMES_NAVIGATION: NavigationBarItem = {
  label: "Hermes",
  options: [
    {
      label: "Chat",
      description: "Have a conversation with a virtual assistant.",
      href: "/hermes/chat",
    },
    {
      label: "Saved Conversations",
      description: "View and resume your saved conversations.",
      href: "/hermes/conversations",
    },
    {
      label: "Manage Personas",
      description: "Configure personas you can interact with.",
      href: "/hermes/personas",
    },
    {
      label: "Manage Models",
      description: "Configure LLM models and their parameters.",
      href: "/hermes/models",
    },
    {
      label: "Manage Traits",
      description: "Create and manage conversation traits.",
      href: "/hermes/traits",
    },
    {
      label: "Manage LoRAs",
      description: "Register LoRAs that can restyle generated images.",
      href: "/hermes/loras",
    },
    {
      label: "Manage Tool Sets",
      description: "Choose which tools a model can call and how to use them.",
      href: "/hermes/tool-sets",
    },
  ],
};
