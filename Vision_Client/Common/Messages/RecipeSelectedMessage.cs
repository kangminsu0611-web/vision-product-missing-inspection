using CommunityToolkit.Mvvm.Messaging.Messages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Models.Domain;

namespace Vision_Client.Common.Messages
{
    public class RecipeSelectedMessage : ValueChangedMessage<Recipe>
    {
        public ProductModel Model { get; }

        public RecipeSelectedMessage(Recipe value, ProductModel model = null) : base(value)
        {
            Model = model;
        }
    }
}
