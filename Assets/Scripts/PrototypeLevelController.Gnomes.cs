using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class PrototypeLevelController
{

    private void UpdateGnomes()
    {
        if (caughtSequenceActive)
            return;

        foreach (GnomeGuard gnome in gnomes)
        {
            if (gnome.UsesFirstMaze ? firstDoorUnlocked : runeDoor != null)
                continue;

            if (IsGnomeVisible(gnome))
                continue;

            Vector2Int playerCell = gnome.UsesFirstMaze
                ? GetFirstMazeCell(PlayerPosition)
                : GetCell(PlayerPosition);
            Vector2Int gnomeCell = gnome.UsesFirstMaze
                ? GetFirstMazeCell(gnome.Root.position)
                : GetCell(gnome.Root.position);
            bool[,,] passages = gnome.UsesFirstMaze ? firstMazePassages : mazePassages;
            int width = gnome.UsesFirstMaze ? FirstMazeWidth : MazeWidth;
            int height = gnome.UsesFirstMaze ? FirstMazeHeight : MazeHeight;

            if (!gnome.HasPath || Time.time >= gnome.NextPathUpdate ||
                gnomeCell != gnome.LastCell || playerCell != gnome.LastPlayerCell)
            {
                gnome.NextCell = FindNextCell(passages, width, height, gnomeCell, playerCell);
                gnome.LastCell = gnomeCell;
                gnome.LastPlayerCell = playerCell;
                gnome.NextPathUpdate = Time.time + 0.35f;
                gnome.HasPath = true;
            }

            Vector3 destination = gnomeCell == playerCell
                ? PlayerPosition
                : levelRoot.TransformPoint(gnome.UsesFirstMaze
                    ? FirstMazeCellCenter(gnome.NextCell)
                    : CellCenter(gnome.NextCell));
            gnome.Enemy.MoveTowards(destination);

            Vector3 distanceToPlayer = PlayerPosition - gnome.Root.position;
            distanceToPlayer.y = 0f;
            if (distanceToPlayer.sqrMagnitude < 0.7f * 0.7f && caughtCooldown <= 0f)
            {
                StartCoroutine(GnomeAttack(gnome));
                return;
            }
        }
    }


    private bool IsGnomeVisible(GnomeGuard gnome)
    {
        Vector3 target = gnome.Root.position + Vector3.up * 1.1f;
        Vector3 viewport = playerCamera.WorldToViewportPoint(target);
        if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f ||
            viewport.y < 0f || viewport.y > 1f)
            return false;

        Vector3 toGnome = target - playerCamera.transform.position;
        if (Physics.Raycast(playerCamera.transform.position, toGnome.normalized,
                out RaycastHit hit, toGnome.magnitude, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide))
            return hit.collider.transform == gnome.Root ||
                   hit.collider.transform.IsChildOf(gnome.Root);

        return false;
    }


    private Vector2Int FindNextCell(
        bool[,,] passages, int width, int height, Vector2Int from, Vector2Int target)
    {
        if (from == target)
            return from;

        bool[,] visited = new bool[width, height];
        Vector2Int[,] firstStep = new Vector2Int[width, height];
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        visited[from.x, from.y] = true;
        queue.Enqueue(from);

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            for (int direction = 0; direction < 4; direction++)
            {
                if (!passages[current.x, current.y, direction])
                    continue;

                Vector2Int next = new Vector2Int(
                    current.x + DirectionX[direction],
                    current.y + DirectionZ[direction]);
                if (next.x < 0 || next.x >= width || next.y < 0 || next.y >= height)
                    continue;
                if (visited[next.x, next.y])
                    continue;

                visited[next.x, next.y] = true;
                firstStep[next.x, next.y] = current == from ? next : firstStep[current.x, current.y];
                if (next == target)
                    return firstStep[next.x, next.y];
                queue.Enqueue(next);
            }
        }

        return from;
    }


    private Vector2Int GetCell(Vector3 worldPosition)
    {
        Vector3 local = levelRoot.InverseTransformPoint(worldPosition);
        int column = Mathf.Clamp(Mathf.FloorToInt((local.x - MazeMinX) / MazeCellSize), 0, MazeWidth - 1);
        int row = Mathf.Clamp(Mathf.FloorToInt((local.z - MazeMinZ) / MazeCellSize), 0, MazeHeight - 1);
        return new Vector2Int(column, row);
    }


    private Vector2Int GetFirstMazeCell(Vector3 worldPosition)
    {
        Vector3 local = levelRoot.InverseTransformPoint(worldPosition);
        int column = Mathf.Clamp(Mathf.FloorToInt((local.x - MazeMinX) / MazeCellSize), 0, FirstMazeWidth - 1);
        int row = Mathf.Clamp(
            Mathf.FloorToInt((local.z - FirstMazeMinZ) / MazeCellSize), 0, FirstMazeHeight - 1);
        return new Vector2Int(column, row);
    }


    private Vector3 CellCenter(Vector2Int cell)
    {
        return new Vector3(
            MazeMinX + (cell.x + 0.5f) * MazeCellSize,
            0f,
            MazeMinZ + (cell.y + 0.5f) * MazeCellSize);
    }


    private Vector3 FirstMazeCellCenter(Vector2Int cell)
    {
        return new Vector3(
            MazeMinX + (cell.x + 0.5f) * MazeCellSize,
            0f,
            FirstMazeMinZ + (cell.y + 0.5f) * MazeCellSize);
    }


    private IEnumerator GnomeAttack(GnomeGuard gnome)
    {
        caughtSequenceActive = true;
        playing = false;
        SetPlayerMovementEnabled(false);


        Transform gnomeRoot = gnome.Root;
        Vector3 jumpStart = gnomeRoot.position;
        const float jumpDuration = 0.55f;
        float elapsed = 0f;
        while (elapsed < jumpDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / jumpDuration);
            Vector3 facePosition = playerCamera.transform.TransformPoint(GetFaceAttachmentPosition(gnome));
            gnomeRoot.position = Vector3.Lerp(jumpStart, facePosition, progress) +
                                 Vector3.up * (Mathf.Sin(progress * Mathf.PI) * 0.8f);

            Vector3 direction = playerCamera.transform.position - gnomeRoot.position;
            if (direction.sqrMagnitude > 0.001f)
                gnomeRoot.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);

            yield return null;
        }

        gnomeRoot.SetParent(playerCamera.transform, true);
        gnomeRoot.localPosition = GetFaceAttachmentPosition(gnome);
        gnomeRoot.localRotation = Quaternion.Euler(0f, 180f, 0f);

        yield return new WaitForSeconds(2f);

        RestartAtKeyPuzzle();
    }


    private Vector3 GetFaceAttachmentPosition(GnomeGuard gnome)
    {
        float cameraScale = Mathf.Max(Mathf.Abs(playerCamera.transform.lossyScale.y), 0.001f);
        return new Vector3(0f, -gnome.FaceHeight / cameraScale, 0.45f);
    }
}
