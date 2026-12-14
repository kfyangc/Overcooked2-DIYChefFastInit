using Team17.Online;

namespace OC2DIYChef
{
    public static partial class DIYChefCustomisation
    {
        private static void OnUserRemoved(User _user, int _idx)
        {
            PlayerHats.Remove(_user);
            for (int i = _idx; i < 3; i++) userDIYChefID[i] = userDIYChefID[i + 1];
            userDIYChefID[3] = ChefIdentity.Official;
            PlayerHatNetwork.Broadcast();
        }

        public static void OnUserAdded(User _user)
        {
            int player = ServerUserSystem.m_Users.FindIndex((User x) => x == _user);
            if (player != -1)
            {
                for (int i = 3; i > player; i--)
                    userDIYChefID[i] = userDIYChefID[i - 1];
                userDIYChefID[player] = ChefIdentity.Official;
            }
            PlayerHatNetwork.Broadcast();
        }

    }
}
