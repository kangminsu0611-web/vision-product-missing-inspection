using CommunityToolkit.Mvvm.Messaging.Messages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Models;

namespace Vision_Client.Common
{
    public class RecipeSelectedMessage : ValueChangedMessage<Recipe>
    {
        public RecipeSelectedMessage(Recipe value) : base(value)
        {

        }
    }
}
