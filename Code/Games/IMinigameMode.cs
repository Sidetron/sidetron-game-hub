namespace SidetronGameHub;

/// <summary>
/// Common contract implemented by each of the 18 playable party minigames in Sidetron Game Hub.
/// Runs authoritatively on the host during HubPhase.Playing.
/// </summary>
public interface IMinigameMode
{
	MinigameId Id { get; }

	void OnRoundStart( GameHubManager gm, List<HubPlayer> activePlayers );
	void OnRoundTick( GameHubManager gm, List<HubPlayer> activePlayers, float dt );
	void OnPlayerAction( GameHubManager gm, HubPlayer actor, Vector3 aimDir, List<HubPlayer> activePlayers );
	void OnPlayerDisconnected( GameHubManager gm, List<HubPlayer> activePlayers );
}
