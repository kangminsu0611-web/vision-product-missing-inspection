using CommunityToolkit.Mvvm.Messaging.Messages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Models.Domain;

namespace Vision_Client.Common.Messages
{
    public class RecipeAppliedMessage : ValueChangedMessage<Recipe>
    {
        private bool v;

        public ProductModel Model { get; }

        public RecipeAppliedMessage(Recipe value, ProductModel model = null) : base(value)
        {
            Model = model;
        }
    }
}
