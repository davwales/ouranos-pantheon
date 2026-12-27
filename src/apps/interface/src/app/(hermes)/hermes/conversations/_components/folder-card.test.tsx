import { FolderCard } from "@/app/(hermes)/hermes/conversations/_components/folder-card";
import { type ConversationFolder } from "@/app/(hermes)/hermes/conversations/_components/folder-types";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

const folder: ConversationFolder = {
  id: "f-1",
  name: "Recipes",
  isPublic: true,
  parentFolderId: null,
  conversationCount: 1,
  subfolderCount: 0,
  createdAt: "2026-10-01T00:00:00Z",
  updatedAt: "2026-10-01T00:00:00Z",
  children: [],
  depth: 0,
};

describe("FolderCard", () => {
  it("WhenItHasActions_ShouldOfferTheActionsMenu", () => {
    // Arrange & Act
    render(
      <FolderCard
        folder={folder}
        conversationCount={1}
        subfolderCount={0}
        onClick={vi.fn()}
        onCreateSubfolder={vi.fn()}
        onEdit={vi.fn()}
        onDelete={vi.fn()}
      />,
    );

    // Assert
    expect(
      screen.getByRole("button", { name: "Folder actions" }),
    ).toBeInTheDocument();
  });

  it("WhenItHasNoActions_ShouldHideTheActionsMenu", () => {
    // Arrange & Act
    render(
      <FolderCard
        folder={folder}
        conversationCount={1}
        subfolderCount={0}
        onClick={vi.fn()}
      />,
    );

    // Assert
    expect(
      screen.queryByRole("button", { name: "Folder actions" }),
    ).not.toBeInTheDocument();
    expect(screen.getByText("Recipes")).toBeInTheDocument();
  });

  it("WhenDeleting_ShouldConfirmWithoutOpeningTheFolder", async () => {
    // Arrange
    const onClick = vi.fn();
    const onDelete = vi.fn();
    render(
      <FolderCard
        folder={folder}
        conversationCount={1}
        subfolderCount={0}
        onClick={onClick}
        onDelete={onDelete}
      />,
    );

    // Act
    fireEvent.keyDown(screen.getByRole("button", { name: "Folder actions" }), {
      key: "Enter",
    });
    fireEvent.click(await screen.findByRole("menuitem", { name: "Delete" }));
    fireEvent.click(await screen.findByRole("button", { name: "Delete Folder" }));

    // Assert
    await waitFor(() => expect(onDelete).toHaveBeenCalledOnce());
    expect(onClick).not.toHaveBeenCalled();
  });
});
